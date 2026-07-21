using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TravelWeb.Data;

namespace TravelWeb.Controllers
{
    public class BlogController : Controller
    {
        private readonly TravelDbContext _context;

        public BlogController(TravelDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? search, string? category, int page = 1)
        {
            const int pageSize = 6;
            var query = _context.Blogs.Where(b => b.Status == "published");

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(b => b.Title.Contains(search) || (b.Summary ?? "").Contains(search));

            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(b => b.Category == category);

            int total = await query.CountAsync();
            var blogs = await query
                .OrderByDescending(b => b.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Category = category;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling((double)total / pageSize);
            ViewBag.Categories = await _context.Blogs
                .Where(b => b.Status == "published" && b.Category != null)
                .Select(b => b.Category!)
                .Distinct()
                .ToListAsync();

            return View(blogs);
        }

        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return NotFound();

            var blog = await _context.Blogs
                .FirstOrDefaultAsync(b => b.Status == "published" && (b.Slug == id || b.BlogId.ToString() == id));

            if (blog == null) return NotFound();

            blog.ViewCount++;
            await _context.SaveChangesAsync();

            ViewBag.RelatedBlogs = await _context.Blogs
                .Where(b => b.Status == "published" && b.BlogId != blog.BlogId && b.Category == blog.Category)
                .OrderByDescending(b => b.CreatedAt)
                .Take(3)
                .ToListAsync();

            return View(blog);
        }
    }
}
