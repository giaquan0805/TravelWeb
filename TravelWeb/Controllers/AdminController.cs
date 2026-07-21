using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TravelWeb.Data;
using TravelWeb.Models;

namespace TravelWeb.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly TravelDbContext _context;
        private readonly IWebHostEnvironment _env;

        public AdminController(TravelDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        private async Task<string?> SaveImage(IFormFile? file, string folderName = "tours", string prefix = "img")
        {
            if (file == null || file.Length == 0) return null;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            if (!allowed.Contains(ext)) return null;

            var fileName = $"{prefix}_{DateTime.Now.Ticks}{ext}";
            var folder = Path.Combine(_env.WebRootPath, "images", folderName);
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            var filePath = Path.Combine(folder, fileName);
            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return $"/images/{folderName}/{fileName}";
        }

        private async Task<string?> SaveDestinationImage(IFormFile? file) => await SaveImage(file, "destinations", "dest");

        private static string CreateSlug(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            string normalized = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            foreach (char c in normalized)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            var slug = builder.ToString().Normalize(NormalizationForm.FormC);
            slug = slug.Replace('đ', 'd').Replace('Đ', 'd');
            slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
            slug = Regex.Replace(slug, @"\s+", "-").Trim('-');
            slug = Regex.Replace(slug, @"-+", "-");
            return slug;
        }

        private static bool IsValidPromotion(Promotion promotion, decimal orderAmount)
        {
            var today = DateTime.Today;
            return promotion.IsActive
                && orderAmount >= promotion.MinOrderAmount
                && (!promotion.StartDate.HasValue || promotion.StartDate.Value.Date <= today)
                && (!promotion.EndDate.HasValue || promotion.EndDate.Value.Date >= today)
                && (!promotion.UsageLimit.HasValue || promotion.UsedCount < promotion.UsageLimit.Value);
        }

        private async Task RecalculateTourRating(int tourId)
        {
            var tour = await _context.Tours.FindAsync(tourId);
            if (tour == null) return;

            var approvedReviews = await _context.Reviews
                .Where(r => r.TourId == tourId && r.Status == "approved")
                .ToListAsync();

            tour.RatingAvg = approvedReviews.Any()
                ? Math.Round((decimal)approvedReviews.Average(r => r.Rating), 2)
                : 0;

            await _context.SaveChangesAsync();
        }

        // Dashboard
        public async Task<IActionResult> Index()
        {
            ViewBag.TotalTours = await _context.Tours.CountAsync();
            ViewBag.TotalUsers = await _context.Users.CountAsync();
            ViewBag.TotalBookings = await _context.Bookings.CountAsync();
            ViewBag.TotalRevenue = await _context.Bookings
                .Where(b => b.PaymentStatus == "paid")
                .SumAsync(b => (decimal?)b.FinalAmount) ?? 0;

            ViewBag.PendingBookings = await _context.Bookings.CountAsync(b => b.BookingStatus == "pending");
            ViewBag.TotalContacts = await _context.Contacts.CountAsync(c => c.Status == "new");
            ViewBag.TotalReviews = await _context.Reviews.CountAsync(r => r.Status == "pending");
            ViewBag.TotalBlogs = await _context.Blogs.CountAsync();
            ViewBag.TotalPromotions = await _context.Promotions.CountAsync(p => p.IsActive);

            ViewBag.RecentBookings = await _context.Bookings
                .Include(b => b.Tour)
                .Include(b => b.User)
                .OrderByDescending(b => b.BookedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.TopTours = await _context.Tours
                .OrderByDescending(t => t.BookingCount)
                .Take(5)
                .ToListAsync();

            return View();
        }

        // QL TOUR
        public async Task<IActionResult> Tours(string? search)
        {
            var query = _context.Tours
                .Include(t => t.Destination)
                .Include(t => t.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(t => t.Name.Contains(search));

            var tours = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
            ViewBag.Search = search;
            return View(tours);
        }

        public async Task<IActionResult> CreateTour()
        {
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(new Tour());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateTour(Tour tour, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "tours", "tour");
                if (imagePath != null) tour.ThumbnailUrl = imagePath;

                if (string.IsNullOrWhiteSpace(tour.Slug)) tour.Slug = CreateSlug(tour.Name);
                tour.CreatedAt = DateTime.Now;
                tour.Status = string.IsNullOrWhiteSpace(tour.Status) ? "active" : tour.Status;
                _context.Tours.Add(tour);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm tour mới thành công!";
                return RedirectToAction(nameof(Tours));
            }
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(tour);
        }

        public async Task<IActionResult> EditTour(int id)
        {
            var tour = await _context.Tours.FindAsync(id);
            if (tour == null) return NotFound();
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(tour);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditTour(Tour tour, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "tours", "tour");
                if (imagePath != null) tour.ThumbnailUrl = imagePath;
                if (string.IsNullOrWhiteSpace(tour.Slug)) tour.Slug = CreateSlug(tour.Name);

                _context.Tours.Update(tour);
                await _context.SaveChangesAsync();
                TempData["Success"] = "✅ Cập nhật tour thành công!";
                return RedirectToAction(nameof(Tours));
            }
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(tour);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteTour(int id)
        {
            var tour = await _context.Tours.FindAsync(id);
            if (tour != null)
            {
                _context.Tours.Remove(tour);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa tour!";
            }
            return RedirectToAction(nameof(Tours));
        }

        // QL ĐIỂM ĐẾN
        public async Task<IActionResult> Destinations()
        {
            var destinations = await _context.Destinations.OrderBy(d => d.Name).ToListAsync();
            return View(destinations);
        }

        public IActionResult CreateDestination() => View(new Destination());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateDestination(Destination destination, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveDestinationImage(imageFile);
                if (imagePath != null) destination.ThumbnailUrl = imagePath;
                if (string.IsNullOrWhiteSpace(destination.Slug)) destination.Slug = CreateSlug(destination.Name);

                destination.CreatedAt = DateTime.Now;
                _context.Destinations.Add(destination);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm điểm đến thành công!";
                return RedirectToAction(nameof(Destinations));
            }
            return View(destination);
        }

        public async Task<IActionResult> EditDestination(int id)
        {
            var d = await _context.Destinations.FindAsync(id);
            if (d == null) return NotFound();
            return View(d);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditDestination(Destination destination, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveDestinationImage(imageFile);
                if (imagePath != null) destination.ThumbnailUrl = imagePath;
                if (string.IsNullOrWhiteSpace(destination.Slug)) destination.Slug = CreateSlug(destination.Name);

                _context.Destinations.Update(destination);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thành công!";
                return RedirectToAction(nameof(Destinations));
            }
            return View(destination);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDestination(int id)
        {
            var d = await _context.Destinations.FindAsync(id);
            if (d != null)
            {
                bool hasTours = await _context.Tours.AnyAsync(t => t.DestinationId == id);
                if (hasTours)
                {
                    TempData["Success"] = "Không thể xóa! Có tour đang dùng điểm đến này.";
                }
                else
                {
                    _context.Destinations.Remove(d);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "🗑️ Đã xóa điểm đến!";
                }
            }
            return RedirectToAction(nameof(Destinations));
        }

        // QL DANH MỤC
        public async Task<IActionResult> Categories()
        {
            var cats = await _context.Categories.Include(c => c.Tours).ToListAsync();
            return View(cats);
        }

        public IActionResult CreateCategory() => View(new Category());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(Category category, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "categories", "cat");
                if (imagePath != null) category.ThumbnailUrl = imagePath;

                if (string.IsNullOrWhiteSpace(category.Slug))
                    category.Slug = CreateSlug(category.Name);

                _context.Categories.Add(category);
                await _context.SaveChangesAsync();
                TempData["Success"] = "✅ Thêm danh mục thành công!";
                return RedirectToAction(nameof(Categories));
            }
            return View(category);
        }

        public async Task<IActionResult> EditCategory(int id)
        {
            var c = await _context.Categories.FindAsync(id);
            if (c == null) return NotFound();
            return View(c);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(Category category, IFormFile? imageFile, bool removeImage = false)
        {
            if (ModelState.IsValid)
            {
                var existing = await _context.Categories.AsNoTracking()
                                             .FirstOrDefaultAsync(c => c.CategoryId == category.CategoryId);

                if (removeImage)
                {
                    if (!string.IsNullOrEmpty(existing?.ThumbnailUrl))
                    {
                        var oldPath = Path.Combine(_env.WebRootPath, existing.ThumbnailUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
                    }
                    category.ThumbnailUrl = null;
                }
                else if (imageFile != null && imageFile.Length > 0)
                {
                    // Upload ảnh mới, xóa ảnh cũ
                    if (!string.IsNullOrEmpty(existing?.ThumbnailUrl))
                    {
                        var oldPath = Path.Combine(_env.WebRootPath, existing.ThumbnailUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
                    }
                    var imagePath = await SaveImage(imageFile, "categories", "cat");
                    if (imagePath != null) category.ThumbnailUrl = imagePath;
                }
                else
                {
                    // Giữ nguyên ảnh cũ
                    category.ThumbnailUrl = existing?.ThumbnailUrl;
                }

                if (string.IsNullOrWhiteSpace(category.Slug))
                    category.Slug = CreateSlug(category.Name);

                _context.Categories.Update(category);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thành công!";
                return RedirectToAction(nameof(Categories));
            }
            return View(category);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var c = await _context.Categories.FindAsync(id);
            if (c != null)
            {
                bool hasTours = await _context.Tours.AnyAsync(t => t.CategoryId == id);
                if (hasTours)
                {
                    TempData["Success"] = "Không thể xóa! Có tour đang dùng danh mục này.";
                }
                else
                {
                    _context.Categories.Remove(c);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "🗑️ Đã xóa danh mục!";
                }
            }
            return RedirectToAction(nameof(Categories));
        }

        // QL GIỚI THIỆU
        public async Task<IActionResult> About()
        {
            var about = await _context.AboutContents.FirstOrDefaultAsync()
                        ?? new TravelWeb.Models.AboutContent();
            return View(about);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAbout(
            TravelWeb.Models.AboutContent about,
            IFormFile? heroImageFile,
            IFormFile? storyImageFile,
            IFormFile? teamImageFile)
        {
            var heroPath = await SaveImage(heroImageFile, "about", "hero");
            if (heroPath != null) about.HeroImageUrl = heroPath;

            var storyPath = await SaveImage(storyImageFile, "about", "story");
            if (storyPath != null) about.StoryImageUrl = storyPath;

            var teamPath = await SaveImage(teamImageFile, "about", "team");
            if (teamPath != null) about.TeamImageUrl = teamPath;

            about.UpdatedAt = DateTime.Now;

            var existing = await _context.AboutContents.FindAsync(about.Id);
            if (existing == null)
            {
                _context.AboutContents.Add(about);
            }
            else
            {
                if (heroPath == null) about.HeroImageUrl = existing.HeroImageUrl;
                if (storyPath == null) about.StoryImageUrl = existing.StoryImageUrl;
                if (teamPath == null) about.TeamImageUrl = existing.TeamImageUrl;

                _context.Entry(existing).CurrentValues.SetValues(about);
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật trang Giới thiệu!";
            return RedirectToAction(nameof(About));
        }


        // QL BOOKING
        public async Task<IActionResult> Bookings(string? status)
        {
            var query = _context.Bookings
                .Include(b => b.Tour)
                .Include(b => b.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(b => b.BookingStatus == status);

            var bookings = await query.OrderByDescending(b => b.BookedAt).ToListAsync();
            ViewBag.Status = status;
            return View(bookings);
        }

        public async Task<IActionResult> BookingDetail(int id)
        {
            var booking = await _context.Bookings
                .Include(b => b.Tour)
                    .ThenInclude(t => t!.Destination)
                .Include(b => b.User)
                .FirstOrDefaultAsync(b => b.BookingId == id);
            if (booking == null) return NotFound();
            return View(booking);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBookingStatus(int id, string status)
        {
            var allowed = new[] { "pending", "confirmed", "cancelled", "completed" };
            if (!allowed.Contains(status)) return BadRequest();

            var booking = await _context.Bookings.FindAsync(id);
            if (booking != null)
            {
                booking.BookingStatus = status;
                if (status == "confirmed" && booking.PaymentStatus == "unpaid")
                {
                    booking.PaymentStatus = "paid";
                }
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã cập nhật trạng thái: {status}";
            }
            return RedirectToAction(nameof(Bookings));
        }

        // QL THANH TOÁN
        public async Task<IActionResult> Payments(string? status, string? search)
        {
            var query = _context.Bookings
                .Include(b => b.Tour)
                .Include(b => b.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(b => b.PaymentStatus == status);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(b => (b.BookingCode ?? "").Contains(search) || b.ContactName.Contains(search) || b.ContactPhone.Contains(search));

            ViewBag.Status = status;
            ViewBag.Search = search;
            ViewBag.PaidTotal = await _context.Bookings.Where(b => b.PaymentStatus == "paid").SumAsync(b => (decimal?)b.FinalAmount) ?? 0;
            ViewBag.UnpaidTotal = await _context.Bookings.Where(b => b.PaymentStatus != "paid").SumAsync(b => (decimal?)b.FinalAmount) ?? 0;

            return View(await query.OrderByDescending(b => b.BookedAt).ToListAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePaymentStatus(int id, string paymentStatus)
        {
            var allowed = new[] { "unpaid", "waiting", "paid", "refunded" };
            if (!allowed.Contains(paymentStatus)) return BadRequest();

            var booking = await _context.Bookings.FindAsync(id);
            if (booking != null)
            {
                booking.PaymentStatus = paymentStatus;
                if (paymentStatus == "paid" && booking.BookingStatus == "pending")
                {
                    booking.BookingStatus = "confirmed";
                }
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã cập nhật thanh toán!";
            }
            return RedirectToAction(nameof(Payments));
        }

        // QL USER
        public async Task<IActionResult> Users(string? search)
        {
            var query = _context.Users.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(u => u.FullName.Contains(search) || u.Email.Contains(search));

            var users = await query.OrderByDescending(u => u.CreatedAt).ToListAsync();
            ViewBag.Search = search;
            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null)
            {
                user.Status = user.Status == "active" ? "banned" : "active";
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã {(user.Status == "active" ? "mở khóa" : "khóa")} tài khoản!";
            }
            return RedirectToAction(nameof(Users));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user != null && user.RoleId != 1)
            {
                _context.Users.Remove(user);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa user!";
            }
            return RedirectToAction(nameof(Users));
        }

        // QL ĐÁNH GIÁ
        public async Task<IActionResult> Reviews(string? status)
        {
            var query = _context.Reviews
                .Include(r => r.Tour)
                .Include(r => r.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(r => r.Status == status);

            ViewBag.Status = status;
            return View(await query.OrderByDescending(r => r.CreatedAt).ToListAsync());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateReviewStatus(int id, string status)
        {
            var allowed = new[] { "pending", "approved", "hidden" };
            if (!allowed.Contains(status)) return BadRequest();

            var review = await _context.Reviews.FindAsync(id);
            if (review != null)
            {
                review.Status = status;
                await _context.SaveChangesAsync();
                await RecalculateTourRating(review.TourId);
                TempData["Success"] = "Đã cập nhật đánh giá!";
            }
            return RedirectToAction(nameof(Reviews));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var review = await _context.Reviews.FindAsync(id);
            if (review != null)
            {
                var tourId = review.TourId;
                _context.Reviews.Remove(review);
                await _context.SaveChangesAsync();
                await RecalculateTourRating(tourId);
                TempData["Success"] = "🗑️ Đã xóa đánh giá!";
            }
            return RedirectToAction(nameof(Reviews));
        }

        // QL KHUYẾN MÃI
        public async Task<IActionResult> Promotions(string? search)
        {
            var query = _context.Promotions.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Code.Contains(search) || p.Title.Contains(search));

            ViewBag.Search = search;
            return View(await query.OrderByDescending(p => p.CreatedAt).ToListAsync());
        }

        public IActionResult CreatePromotion()
        {
            return View(new Promotion { StartDate = DateTime.Today, EndDate = DateTime.Today.AddMonths(1), IsActive = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePromotion(Promotion promotion)
        {
            promotion.Code = (promotion.Code ?? string.Empty).Trim().ToUpperInvariant();
            if (promotion.DiscountPercent <= 0 && promotion.DiscountAmount <= 0)
                ModelState.AddModelError(string.Empty, "Vui lòng nhập phần trăm giảm hoặc số tiền giảm.");
            if (await _context.Promotions.AnyAsync(p => p.Code == promotion.Code))
                ModelState.AddModelError(nameof(Promotion.Code), "Mã coupon đã tồn tại.");

            if (ModelState.IsValid)
            {
                promotion.CreatedAt = DateTime.Now;
                _context.Promotions.Add(promotion);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm khuyến mãi thành công!";
                return RedirectToAction(nameof(Promotions));
            }
            return View(promotion);
        }

        public async Task<IActionResult> EditPromotion(int id)
        {
            var promotion = await _context.Promotions.FindAsync(id);
            if (promotion == null) return NotFound();
            return View(promotion);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPromotion(Promotion promotion)
        {
            promotion.Code = (promotion.Code ?? string.Empty).Trim().ToUpperInvariant();
            if (promotion.DiscountPercent <= 0 && promotion.DiscountAmount <= 0)
                ModelState.AddModelError(string.Empty, "Vui lòng nhập phần trăm giảm hoặc số tiền giảm.");
            if (await _context.Promotions.AnyAsync(p => p.Code == promotion.Code && p.PromotionId != promotion.PromotionId))
                ModelState.AddModelError(nameof(Promotion.Code), "Mã coupon đã tồn tại.");

            if (ModelState.IsValid)
            {
                _context.Promotions.Update(promotion);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật khuyến mãi thành công!";
                return RedirectToAction(nameof(Promotions));
            }
            return View(promotion);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePromotion(int id)
        {
            var promotion = await _context.Promotions.FindAsync(id);
            if (promotion != null)
            {
                _context.Promotions.Remove(promotion);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa khuyến mãi!";
            }
            return RedirectToAction(nameof(Promotions));
        }

        // QL TIN TỨC
        public async Task<IActionResult> Blogs(string? search, string? status)
        {
            var query = _context.Blogs.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(b => b.Title.Contains(search) || (b.Category ?? "").Contains(search));
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(b => b.Status == status);

            ViewBag.Search = search;
            ViewBag.Status = status;
            return View(await query.OrderByDescending(b => b.CreatedAt).ToListAsync());
        }

        public IActionResult CreateBlog() => View(new Blog { Status = "published" });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBlog(Blog blog, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "blogs", "blog");
                if (imagePath != null) blog.ThumbnailUrl = imagePath;
                if (string.IsNullOrWhiteSpace(blog.Slug)) blog.Slug = CreateSlug(blog.Title);
                blog.CreatedAt = DateTime.Now;
                _context.Blogs.Add(blog);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm bài viết thành công!";
                return RedirectToAction(nameof(Blogs));
            }
            return View(blog);
        }

        public async Task<IActionResult> EditBlog(int id)
        {
            var blog = await _context.Blogs.FindAsync(id);
            if (blog == null) return NotFound();
            return View(blog);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditBlog(Blog blog, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "blogs", "blog");
                if (imagePath != null) blog.ThumbnailUrl = imagePath;
                if (string.IsNullOrWhiteSpace(blog.Slug)) blog.Slug = CreateSlug(blog.Title);

                _context.Blogs.Update(blog);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật bài viết thành công!";
                return RedirectToAction(nameof(Blogs));
            }
            return View(blog);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBlog(int id)
        {
            var blog = await _context.Blogs.FindAsync(id);
            if (blog != null)
            {
                _context.Blogs.Remove(blog);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa bài viết!";
            }
            return RedirectToAction(nameof(Blogs));
        }

        // QL BANNER
        public async Task<IActionResult> Banners()
        {
            return View(await _context.Banners.OrderBy(b => b.DisplayOrder).ThenByDescending(b => b.CreatedAt).ToListAsync());
        }

        public IActionResult CreateBanner() => View(new Banner { IsActive = true, ButtonText = "Khám phá ngay" });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBanner(Banner banner, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "banners", "banner");
                if (imagePath != null) banner.ImageUrl = imagePath;
                banner.CreatedAt = DateTime.Now;
                _context.Banners.Add(banner);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm banner thành công!";
                return RedirectToAction(nameof(Banners));
            }
            return View(banner);
        }

        public async Task<IActionResult> EditBanner(int id)
        {
            var banner = await _context.Banners.FindAsync(id);
            if (banner == null) return NotFound();
            return View(banner);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditBanner(Banner banner, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var imagePath = await SaveImage(imageFile, "banners", "banner");
                if (imagePath != null) banner.ImageUrl = imagePath;
                _context.Banners.Update(banner);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật banner thành công!";
                return RedirectToAction(nameof(Banners));
            }
            return View(banner);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBanner(int id)
        {
            var banner = await _context.Banners.FindAsync(id);
            if (banner != null)
            {
                _context.Banners.Remove(banner);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa banner!";
            }
            return RedirectToAction(nameof(Banners));
        }

        // QL LIÊN HỆ
        public async Task<IActionResult> Contacts(string? status, string? search)
        {
            var query = _context.Contacts.AsQueryable();
            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(c => c.Status == status);
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(c => c.FullName.Contains(search) || c.Email.Contains(search) || (c.Phone ?? "").Contains(search));

            ViewBag.Status = status;
            ViewBag.Search = search;
            return View(await query.OrderByDescending(c => c.CreatedAt).ToListAsync());
        }

        public async Task<IActionResult> ContactDetail(int id)
        {
            var contact = await _context.Contacts.FindAsync(id);
            if (contact == null) return NotFound();
            if (contact.Status == "new")
            {
                contact.Status = "read";
                await _context.SaveChangesAsync();
            }
            return View(contact);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateContactStatus(int id, string status)
        {
            var allowed = new[] { "new", "read", "replied" };
            if (!allowed.Contains(status)) return BadRequest();

            var contact = await _context.Contacts.FindAsync(id);
            if (contact != null)
            {
                contact.Status = status;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã cập nhật liên hệ!";
            }
            return RedirectToAction(nameof(Contacts));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteContact(int id)
        {
            var contact = await _context.Contacts.FindAsync(id);
            if (contact != null)
            {
                _context.Contacts.Remove(contact);
                await _context.SaveChangesAsync();
                TempData["Success"] = "🗑️ Đã xóa liên hệ!";
            }
            return RedirectToAction(nameof(Contacts));
        }
        // QL KHÁCH SẠN
        public async Task<IActionResult> Hotels()
        {
            var hotels = await _context.Hotels
                .Include(h => h.Destination)
                .Include(h => h.Rooms)
                .OrderByDescending(h => h.IsFeatured)
                .ThenBy(h => h.Name)
                .ToListAsync();
            return View(hotels);
        }

        public async Task<IActionResult> CreateHotel()
        {
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            return View(new TravelWeb.Models.Hotel());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateHotel(TravelWeb.Models.Hotel hotel, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var img = await SaveImage(imageFile, "hotels", "hotel");
                if (img != null) hotel.ThumbnailUrl = img;
                if (string.IsNullOrWhiteSpace(hotel.Slug)) hotel.Slug = CreateSlug(hotel.Name);
                hotel.CreatedAt = DateTime.Now;
                _context.Hotels.Add(hotel);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm khách sạn thành công!";
                return RedirectToAction(nameof(Hotels));
            }
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            return View(hotel);
        }

        public async Task<IActionResult> EditHotel(int id)
        {
            var hotel = await _context.Hotels.FindAsync(id);
            if (hotel == null) return NotFound();
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            return View(hotel);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditHotel(TravelWeb.Models.Hotel hotel, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                var existing = await _context.Hotels.AsNoTracking().FirstOrDefaultAsync(h => h.HotelId == hotel.HotelId);
                var img = await SaveImage(imageFile, "hotels", "hotel");
                hotel.ThumbnailUrl = img ?? existing?.ThumbnailUrl;
                if (string.IsNullOrWhiteSpace(hotel.Slug)) hotel.Slug = CreateSlug(hotel.Name);
                _context.Hotels.Update(hotel);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thành công!";
                return RedirectToAction(nameof(Hotels));
            }
            ViewBag.Destinations = await _context.Destinations.ToListAsync();
            return View(hotel);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteHotel(int id)
        {
            var hotel = await _context.Hotels.FindAsync(id);
            if (hotel != null) { _context.Hotels.Remove(hotel); await _context.SaveChangesAsync(); TempData["Success"] = "✅ Đã xóa khách sạn!"; }
            return RedirectToAction(nameof(Hotels));
        }

        public async Task<IActionResult> HotelRooms(int id)
        {
            var hotel = await _context.Hotels.Include(h => h.Rooms).FirstOrDefaultAsync(h => h.HotelId == id);
            if (hotel == null) return NotFound();
            ViewBag.Hotel = hotel;
            return View(hotel.Rooms?.ToList() ?? new List<TravelWeb.Models.Room>());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRoom(TravelWeb.Models.Room room, IFormFile? imageFile)
        {
            var img = await SaveImage(imageFile, "rooms", "room");
            if (img != null) room.ThumbnailUrl = img;
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Thêm phòng thành công!";
            return RedirectToAction(nameof(HotelRooms), new { id = room.HotelId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRoom(TravelWeb.Models.Room room, IFormFile? imageFile)
        {
            var existing = await _context.Rooms.AsNoTracking()
                           .FirstOrDefaultAsync(r => r.RoomId == room.RoomId);
            if (existing == null) return NotFound();

            var img = await SaveImage(imageFile, "rooms", "room");
            room.ThumbnailUrl = img ?? existing.ThumbnailUrl;

            _context.Rooms.Update(room);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã cập nhật phòng thành công!";
            return RedirectToAction(nameof(HotelRooms), new { id = room.HotelId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRoom(int id)
        {
            var room = await _context.Rooms.FindAsync(id);
            if (room != null) { var hid = room.HotelId; _context.Rooms.Remove(room); await _context.SaveChangesAsync(); TempData["Success"] = "✅ Đã xóa phòng!"; return RedirectToAction(nameof(HotelRooms), new { id = hid }); }
            return RedirectToAction(nameof(Hotels));
        }

        public async Task<IActionResult> HotelBookings(string? status)
        {
            var query = _context.HotelBookings
                .Include(b => b.Hotel).Include(b => b.Room).Include(b => b.User)
                .AsQueryable();
            if (!string.IsNullOrEmpty(status)) query = query.Where(b => b.BookingStatus == status);
            ViewBag.Status = status;
            return View(await query.OrderByDescending(b => b.BookedAt).ToListAsync());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateHotelBookingStatus(int id, string status)
        {
            var booking = await _context.HotelBookings.FindAsync(id);
            if (booking != null) { booking.BookingStatus = status; await _context.SaveChangesAsync(); TempData["Success"] = "✅ Đã cập nhật trạng thái!"; }
            return RedirectToAction(nameof(HotelBookings));
        }

        // THỐNG KÊ
        public async Task<IActionResult> Statistics(int? year)
        {
            int selectedYear = year ?? DateTime.Now.Year;
            ViewBag.Year = selectedYear;

            ViewBag.TotalRevenue = await _context.Bookings
                .Where(b => b.PaymentStatus == "paid" && b.BookedAt.Year == selectedYear)
                .SumAsync(b => (decimal?)b.FinalAmount) ?? 0;

            ViewBag.TotalBookings = await _context.Bookings.CountAsync(b => b.BookedAt.Year == selectedYear);
            ViewBag.CompletedBookings = await _context.Bookings.CountAsync(b => b.BookedAt.Year == selectedYear && b.BookingStatus == "completed");
            ViewBag.CancelledBookings = await _context.Bookings.CountAsync(b => b.BookedAt.Year == selectedYear && b.BookingStatus == "cancelled");

            ViewBag.MonthlyRevenue = await _context.Bookings
                .Where(b => b.PaymentStatus == "paid" && b.BookedAt.Year == selectedYear)
                .GroupBy(b => b.BookedAt.Month)
                .Select(g => new MonthlyRevenueStatistic { Month = g.Key, Revenue = g.Sum(b => b.FinalAmount), Count = g.Count() })
                .OrderBy(x => x.Month)
                .ToListAsync();

            ViewBag.TopTours = await _context.Tours
                .OrderByDescending(t => t.BookingCount)
                .Take(10)
                .ToListAsync();

            return View();
        }
    }
}
