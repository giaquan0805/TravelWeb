using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelWeb.Data;
using TravelWeb.Models;

namespace TravelWeb.Controllers
{
    public class HomeController : Controller
    {
        private readonly TravelDbContext _context;

        public HomeController(TravelDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.FeaturedTours = await _context.Tours
                .Include(t => t.Destination)
                .Include(t => t.Category)
                .Where(t => t.Status == "active")
                .OrderByDescending(t => t.IsFeatured)
                .ThenByDescending(t => t.BookingCount)
                .ThenByDescending(t => t.CreatedAt)
                .Take(6)
                .ToListAsync();

            ViewBag.FeaturedDestinations = await _context.Destinations
                .Where(d => d.IsFeatured)
                .Take(6)
                .ToListAsync();

            ViewBag.Categories = await _context.Categories.ToListAsync();

            ViewBag.HomeBanner = await _context.Banners
                .Where(b => b.IsActive)
                .OrderBy(b => b.DisplayOrder)
                .ThenByDescending(b => b.CreatedAt)
                .FirstOrDefaultAsync();

            ViewBag.ActivePromotions = await _context.Promotions
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedAt)
                .Take(10)
                .ToListAsync();

            ViewBag.LatestBlogs = await _context.Blogs
                .Where(b => b.Status == "published" || b.Status == null || b.Status == "")
                .OrderByDescending(b => b.CreatedAt)
                .Take(3)
                .ToListAsync();

            // Khách sạn trang chủ — IsFeatured ưu tiên, bổ sung thêm nếu chưa đủ 4
            ViewBag.FeaturedHotels = await _context.Hotels
                .Include(h => h.Destination)
                .Include(h => h.Rooms.Where(r => r.Status == "active"))
                .Where(h => h.Status == "active")
                .OrderByDescending(h => h.IsFeatured)
                .ThenByDescending(h => h.StarRating)
                .Take(4)
                .ToListAsync();

            return View();
        }

        // Trang giới thiệu 
        public async Task<IActionResult> About()
        {
            var about = await _context.AboutContents.FirstOrDefaultAsync()
                        ?? new AboutContent();
            ViewBag.About = about;
            return View(about);
        }

        public IActionResult Contact() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contact(Contact contact)
        {
            if (ModelState.IsValid)
            {
                _context.Contacts.Add(contact);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cảm ơn bạn! Chúng tôi sẽ liên hệ lại sớm nhất.";
                return RedirectToAction(nameof(Contact));
            }
            return View(contact);
        }

        public IActionResult Error() => View();
    }
}
