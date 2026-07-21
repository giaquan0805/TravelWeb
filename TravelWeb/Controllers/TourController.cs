using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using TravelWeb.Data;
using TravelWeb.Models;

namespace TravelWeb.Controllers
{
    public class TourController : Controller
    {
        private readonly TravelDbContext _context;

        public TourController(TravelDbContext context)
        {
            _context = context;
        }

        // Tour - Danh sách tour
        public async Task<IActionResult> Index(string? search, int? categoryId, int? destinationId, decimal? minPrice, decimal? maxPrice, int page = 1)
        {
            int pageSize = 9;
            var query = _context.Tours
                .Include(t => t.Destination)
                .Include(t => t.Category)
                .Where(t => t.Status == "active");

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(t => t.Name.Contains(search));

            if (categoryId.HasValue)
                query = query.Where(t => t.CategoryId == categoryId);

            if (destinationId.HasValue)
                query = query.Where(t => t.DestinationId == destinationId);

            if (minPrice.HasValue)
                query = query.Where(t => t.PriceAdult >= minPrice);

            if (maxPrice.HasValue)
                query = query.Where(t => t.PriceAdult <= maxPrice);

            int total = await query.CountAsync();
            var tours = await query
                .OrderByDescending(t => t.IsFeatured)
                .ThenByDescending(t => t.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling((double)total / pageSize);
            ViewBag.Search = search;
            ViewBag.CategoryId = categoryId;
            ViewBag.DestinationId = destinationId;
            ViewBag.MinPrice = minPrice;
            ViewBag.MaxPrice = maxPrice;

            return View(tours);
        }

        public async Task<IActionResult> Details(int id)
        {
            var tour = await _context.Tours
                .Include(t => t.Destination)
                .Include(t => t.Category)
                .Include(t => t.Reviews!)
                    .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(t => t.TourId == id);

            if (tour == null) return NotFound();

            tour.ViewCount++;
            await _context.SaveChangesAsync();

            ViewBag.RelatedTours = await _context.Tours
                .Include(t => t.Destination)
                .Where(t => t.CategoryId == tour.CategoryId && t.TourId != tour.TourId && t.Status == "active")
                .Take(3)
                .ToListAsync();

            // Khách sạn cùng điểm đến với tour
            ViewBag.SuggestedHotels = await _context.Hotels
                .Include(h => h.Destination)
                .Include(h => h.Rooms.Where(r => r.Status == "active"))
                .Where(h => h.DestinationId == tour.DestinationId && h.Status == "active")
                .OrderByDescending(h => h.IsFeatured)
                .ThenByDescending(h => h.StarRating)
                .Take(3)
                .ToListAsync();

            if (User.Identity?.IsAuthenticated == true)
            {
                int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
                ViewBag.CanReview = await _context.Bookings.AnyAsync(b => b.UserId == userId && b.TourId == id && (b.BookingStatus == "confirmed" || b.BookingStatus == "completed"));
                ViewBag.HasReviewed = await _context.Reviews.AnyAsync(r => r.UserId == userId && r.TourId == id);
            }

            return View(tour);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(int tourId, byte rating, string? title, string? content)
        {
            var tour = await _context.Tours.FindAsync(tourId);
            if (tour == null) return NotFound();

            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
            bool canReview = await _context.Bookings.AnyAsync(b => b.UserId == userId && b.TourId == tourId && (b.BookingStatus == "confirmed" || b.BookingStatus == "completed"));
            if (!canReview)
            {
                TempData["Success"] = "Bạn cần đặt tour thành công trước khi đánh giá.";
                return RedirectToAction(nameof(Details), new { id = tourId });
            }

            bool hasReviewed = await _context.Reviews.AnyAsync(r => r.UserId == userId && r.TourId == tourId);
            if (hasReviewed)
            {
                TempData["Success"] = "Bạn đã đánh giá tour này rồi.";
                return RedirectToAction(nameof(Details), new { id = tourId });
            }

            if (rating < 1 || rating > 5) rating = 5;
            _context.Reviews.Add(new Review
            {
                UserId = userId,
                TourId = tourId,
                Rating = rating,
                Title = title,
                Content = content,
                Status = "pending",
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();

            TempData["Success"] = "Cảm ơn bạn đã đánh giá! Đánh giá sẽ hiển thị sau khi admin duyệt.";
            return RedirectToAction(nameof(Details), new { id = tourId });
        }
    }
}
