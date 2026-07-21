using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using TravelWeb.Data;
using TravelWeb.Models;

namespace TravelWeb.Controllers
{
    public class HotelController : Controller
    {
        private readonly TravelDbContext _context;

        public HotelController(TravelDbContext context)
        {
            _context = context;
        }

        // Danh sách khách sạn 
        public async Task<IActionResult> Index(int? destinationId, int? stars, string? search, int page = 1)
        {
            const int pageSize = 9;

            var query = _context.Hotels
                .Include(h => h.Destination)
                .Include(h => h.Rooms)
                .Where(h => h.Status == "active")
                .AsQueryable();

            if (destinationId.HasValue)
                query = query.Where(h => h.DestinationId == destinationId.Value);

            if (stars.HasValue)
                query = query.Where(h => h.StarRating == stars.Value);

            if (!string.IsNullOrEmpty(search))
                query = query.Where(h => h.Name.Contains(search) || h.Address!.Contains(search));

            int total = await query.CountAsync();

            var hotels = await query
                .OrderByDescending(h => h.IsFeatured)
                .ThenByDescending(h => h.RatingAvg)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Destinations  = await _context.Destinations.ToListAsync();
            ViewBag.DestinationId = destinationId;
            ViewBag.Stars         = stars;
            ViewBag.Search        = search;
            ViewBag.CurrentPage   = page;
            ViewBag.TotalPages    = (int)Math.Ceiling((double)total / pageSize);

            return View(hotels);
        }

        // Chi tiết khách sạn 
        public async Task<IActionResult> Details(int id, DateTime? checkIn, DateTime? checkOut, int guests = 1)
        {
            var hotel = await _context.Hotels
                .Include(h => h.Destination)
                .Include(h => h.Rooms.Where(r => r.Status == "active"))
                .FirstOrDefaultAsync(h => h.HotelId == id && h.Status == "active");

            if (hotel == null) return NotFound();

            // Mặc định check-in = ngày mai, check-out = ngày kia
            ViewBag.CheckIn   = checkIn  ?? DateTime.Today.AddDays(1);
            ViewBag.CheckOut  = checkOut ?? DateTime.Today.AddDays(2);
            ViewBag.Guests    = guests;
            ViewBag.Nights    = checkIn.HasValue && checkOut.HasValue
                                ? Math.Max(1, (checkOut.Value - checkIn.Value).Days)
                                : 1;

            // Khách sạn liên quan cùng điểm đến
            ViewBag.RelatedHotels = await _context.Hotels
                .Include(h => h.Destination)
                .Where(h => h.DestinationId == hotel.DestinationId && h.HotelId != id && h.Status == "active")
                .Take(3).ToListAsync();

            return View(hotel);
        }

        // Form đặt phòng
        [Authorize]
        public async Task<IActionResult> Book(int roomId, DateTime? checkIn, DateTime? checkOut, int guests = 1, int rooms = 1)
        {
            var room = await _context.Rooms
                .Include(r => r.Hotel).ThenInclude(h => h!.Destination)
                .FirstOrDefaultAsync(r => r.RoomId == roomId && r.Status == "active");

            if (room == null) return NotFound();

            var ci = checkIn  ?? DateTime.Today.AddDays(1);
            var co = checkOut ?? DateTime.Today.AddDays(2);
            int nights = Math.Max(1, (co - ci).Days);

            ViewBag.CheckIn   = ci;
            ViewBag.CheckOut  = co;
            ViewBag.Nights    = nights;
            ViewBag.Guests    = guests;
            ViewBag.Rooms     = rooms;
            ViewBag.SubTotal  = room.PricePerNight * nights * rooms;

            return View(room);
        }

        // Xử lý đặt phòng
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Book(int roomId, DateTime checkIn, DateTime checkOut,
            int numGuests, int numRooms, string contactName, string contactPhone,
            string contactEmail, string? specialRequests, string? couponCode)
        {
            var room = await _context.Rooms
                .Include(r => r.Hotel)
                .FirstOrDefaultAsync(r => r.RoomId == roomId && r.Status == "active");

            if (room == null) return NotFound();

            int userId  = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            int nights  = Math.Max(1, (checkOut - checkIn).Days);
            decimal sub = room.PricePerNight * nights * numRooms;

            // Áp dụng mã khuyến mãi
            decimal discount = 0;
            string? usedCoupon = null;
            if (!string.IsNullOrEmpty(couponCode))
            {
                var promo = await _context.Promotions.FirstOrDefaultAsync(p =>
                    p.Code == couponCode && p.IsActive &&
                    p.StartDate <= DateTime.Now && p.EndDate >= DateTime.Now &&
                    p.MinOrderAmount <= sub);

                if (promo != null)
                {
                    discount = promo.DiscountPercent > 0
                        ? Math.Round(sub * promo.DiscountPercent / 100)
                        : promo.DiscountAmount;
                    usedCoupon = couponCode;
                }
            }

            var booking = new HotelBooking
            {
                BookingCode    = "HB" + DateTime.Now.ToString("yyMMddHHmmss"),
                UserId         = userId,
                HotelId        = room.HotelId,
                RoomId         = roomId,
                CheckIn        = checkIn,
                CheckOut       = checkOut,
                NumGuests      = numGuests,
                NumRooms       = numRooms,
                PricePerNight  = room.PricePerNight,
                TotalAmount    = sub,
                FinalAmount    = sub - discount,
                CouponCode     = usedCoupon,
                DiscountAmount = discount,
                ContactName    = contactName,
                ContactPhone   = contactPhone,
                ContactEmail   = contactEmail,
                SpecialRequests = specialRequests,
                BookingStatus  = "pending",
                PaymentStatus  = "unpaid",
                BookedAt       = DateTime.Now
            };

            _context.HotelBookings.Add(booking);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Confirm), new { id = booking.HotelBookingId });
        }

        // Xác nhận đặt phòng
        [Authorize]
        public async Task<IActionResult> Confirm(int id)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            var booking = await _context.HotelBookings
                .Include(b => b.Hotel).ThenInclude(h => h!.Destination)
                .Include(b => b.Room)
                .FirstOrDefaultAsync(b => b.HotelBookingId == id && b.UserId == userId);

            if (booking == null) return NotFound();
            return View(booking);
        }

        // Lịch sử đặt phòng 
        [Authorize]
        public async Task<IActionResult> MyBookings()
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            var bookings = await _context.HotelBookings
                .Include(b => b.Hotel)
                .Include(b => b.Room)
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.BookedAt)
                .ToListAsync();

            return View(bookings);
        }

        // Hủy đặt phòng
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");

            var booking = await _context.HotelBookings
                .FirstOrDefaultAsync(b => b.HotelBookingId == id && b.UserId == userId);

            if (booking != null && booking.BookingStatus == "pending")
            {
                booking.BookingStatus = "cancelled";
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã hủy đặt phòng thành công.";
            }

            return RedirectToAction(nameof(MyBookings));
        }
    }
}
