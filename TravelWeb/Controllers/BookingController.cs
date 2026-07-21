using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using TravelWeb.Data;
using TravelWeb.Models;

namespace TravelWeb.Controllers
{
    [Authorize]
    public class BookingController : Controller
    {
        private readonly TravelDbContext _context;
        private readonly IConfiguration _config;

        public BookingController(TravelDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        public async Task<IActionResult> Create(int tourId)
        {
            var tour = await _context.Tours
                .Include(t => t.Destination)
                .FirstOrDefaultAsync(t => t.TourId == tourId && t.Status == "active");

            if (tour == null) return NotFound();

            ViewBag.Tour = tour;
            ViewBag.ActivePromotions = await _context.Promotions
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedAt)
                .Take(4)
                .ToListAsync();

            return View(new Booking { TourId = tourId, DepartureDate = DateTime.Now.AddDays(7), PaymentMethod = "bank_transfer" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Booking booking)
        {
            var tour = await _context.Tours.FindAsync(booking.TourId);
            if (tour == null) return NotFound();

            decimal adultPrice = tour.PriceAdult * (1 - tour.DiscountPercent / 100);
            decimal childPrice = (tour.PriceChild ?? 0) * (1 - tour.DiscountPercent / 100);
            decimal totalBeforeTourDiscount = booking.NumAdults * tour.PriceAdult + booking.NumChildren * (tour.PriceChild ?? 0);
            decimal totalAfterTourDiscount = booking.NumAdults * adultPrice + booking.NumChildren * childPrice;
            decimal couponDiscount = 0;
            Promotion? appliedPromotion = null;

            if (!string.IsNullOrWhiteSpace(booking.CouponCode))
            {
                string couponCode = booking.CouponCode.Trim().ToUpperInvariant();
                appliedPromotion = await _context.Promotions.FirstOrDefaultAsync(p => p.Code == couponCode);

                if (appliedPromotion == null || !IsPromotionValid(appliedPromotion, totalAfterTourDiscount))
                {
                    ModelState.AddModelError(nameof(Booking.CouponCode), "Mã giảm giá không hợp lệ, hết hạn hoặc chưa đạt giá trị đơn tối thiểu.");
                }
                else
                {
                    booking.CouponCode = appliedPromotion.Code;
                    var percentDiscount = totalAfterTourDiscount * appliedPromotion.DiscountPercent / 100;
                    couponDiscount = Math.Max(percentDiscount, appliedPromotion.DiscountAmount);
                    couponDiscount = Math.Min(couponDiscount, totalAfterTourDiscount);
                }
            }

            if (ModelState.IsValid)
            {
                booking.TotalAmount = totalBeforeTourDiscount;
                booking.DiscountAmount = couponDiscount;
                booking.FinalAmount = Math.Max(totalAfterTourDiscount - couponDiscount, 0);
                booking.BookingCode = "BK" + DateTime.Now.ToString("yyyyMMddHHmmss");
                booking.UserId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                booking.BookedAt = DateTime.Now;
                booking.BookingStatus = "pending";
                booking.PaymentStatus = "unpaid";

                _context.Bookings.Add(booking);
                tour.BookingCount++;
                if (appliedPromotion != null) appliedPromotion.UsedCount++;
                await _context.SaveChangesAsync();

                if (booking.PaymentMethod == "bank_transfer")
                {
                    return RedirectToAction(nameof(Payment), new { id = booking.BookingId });
                }

                return RedirectToAction(nameof(Confirm), new { id = booking.BookingId });
            }

            ViewBag.Tour = tour;
            ViewBag.ActivePromotions = await _context.Promotions
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedAt)
                .Take(4)
                .ToListAsync();
            return View(booking);
        }

        public async Task<IActionResult> Payment(int id)
        {
            var booking = await GetUserBookingQuery()
                .Include(b => b.Tour)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null) return NotFound();

            var bankId = _config["BankInfo:BankId"];
            var bankName = _config["BankInfo:BankName"];
            var accountNo = _config["BankInfo:AccountNumber"];
            var accountName = _config["BankInfo:AccountName"];
            var content = booking.BookingCode ?? string.Empty;
            var amount = booking.FinalAmount.ToString("0", CultureInfo.InvariantCulture);

            ViewBag.QrUrl = $"https://img.vietqr.io/image/{bankId}-{accountNo}-compact2.png" +
                            $"?amount={amount}" +
                            $"&addInfo={Uri.EscapeDataString(content)}" +
                            $"&accountName={Uri.EscapeDataString(accountName ?? "")}";

            ViewBag.BankName = bankName;
            ViewBag.AccountNumber = accountNo;
            ViewBag.AccountName = accountName;
            ViewBag.TransferContent = content;

            return View(booking);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmTransfer(int id)
        {
            var booking = await GetUserBookingQuery().FirstOrDefaultAsync(b => b.BookingId == id);
            if (booking == null) return NotFound();

            if (booking.PaymentStatus == "unpaid")
            {
                booking.PaymentStatus = "waiting";
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã ghi nhận thông báo chuyển khoản. Admin sẽ kiểm tra và xác nhận thanh toán.";
            }

            return RedirectToAction(nameof(Confirm), new { id });
        }

        public async Task<IActionResult> Confirm(int id)
        {
            var booking = await GetUserBookingQuery()
                .Include(b => b.Tour)
                    .ThenInclude(t => t!.Destination)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null) return NotFound();
            return View(booking);
        }

        public async Task<IActionResult> MyBookings()
        {
            var bookings = await GetUserBookingQuery()
                .Include(b => b.Tour)
                    .ThenInclude(t => t!.Destination)
                .OrderByDescending(b => b.BookedAt)
                .ToListAsync();

            return View(bookings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var booking = await GetUserBookingQuery().FirstOrDefaultAsync(b => b.BookingId == id);
            if (booking == null) return NotFound();

            if (booking.BookingStatus == "pending")
            {
                booking.BookingStatus = "cancelled";
                await _context.SaveChangesAsync();
                TempData["Success"] = "Bạn đã hủy booking thành công.";
            }
            else
            {
                TempData["Success"] = "Chỉ có thể hủy booking đang chờ duyệt.";
            }

            return RedirectToAction(nameof(MyBookings));
        }

        private IQueryable<Booking> GetUserBookingQuery()
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            return _context.Bookings.Where(b => b.UserId == userId);
        }

        private static bool IsPromotionValid(Promotion promotion, decimal orderAmount)
        {
            var today = DateTime.Today;
            return promotion.IsActive
                && orderAmount >= promotion.MinOrderAmount
                && (!promotion.StartDate.HasValue || promotion.StartDate.Value.Date <= today)
                && (!promotion.EndDate.HasValue || promotion.EndDate.Value.Date >= today)
                && (!promotion.UsageLimit.HasValue || promotion.UsedCount < promotion.UsageLimit.Value);
        }
    }
}
