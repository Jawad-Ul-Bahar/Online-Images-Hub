using e_project.Models;
using e_project.Services;
using e_project.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace e_project.Controllers
{
    public class AdminsController : Controller
    {
        private static readonly string[] OrderStatuses =
            { "Pending", "Paid", "Processing", "Shipped", "Delivered", "Cancelled" };

        private readonly AppDbContext _context;
        private readonly IPasswordHasher<Admin> _passwordHasher;
        private readonly OrderEmailService _email;

        public AdminsController(AppDbContext context, IPasswordHasher<Admin> passwordHasher, OrderEmailService email)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _email = email;
        }

        private bool IsAdmin => !string.IsNullOrEmpty(HttpContext.Session.GetString("AdminEmail"));
        private IActionResult? Guard() => IsAdmin ? null : RedirectToAction("Login");
        private static string Normalize(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

        // ---------- Auth ----------
        public async Task<IActionResult> Register()
        {
            // First-run bootstrap only: once an admin exists, registration
            // requires an already signed-in admin.
            if (await _context.Admins.AnyAsync() && !IsAdmin) return RedirectToAction("Login");
            ViewBag.FirstAdmin = !await _context.Admins.AnyAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(Admin admin)
        {
            if (await _context.Admins.AnyAsync() && !IsAdmin) return RedirectToAction("Login");

            admin.Email = Normalize(admin.Email);
            admin.FullName = (admin.FullName ?? string.Empty).Trim();
            admin.Role = "Admin";
            ViewBag.FirstAdmin = !await _context.Admins.AnyAsync();

            if (ModelState.IsValid)
            {
                if (await _context.Admins.AnyAsync(a => a.Email == admin.Email))
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                    return View(admin);
                }
                admin.Password = _passwordHasher.HashPassword(admin, admin.Password);
                _context.Admins.Add(admin);
                await _context.SaveChangesAsync();
                TempData["Message"] = "Admin account created. Please log in.";
                return RedirectToAction("Login");
            }
            return View(admin);
        }

        public IActionResult Login() => View(new Admin { FullName = "", Email = "", Password = "" });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            var normalized = Normalize(email);
            var admin = await _context.Admins.FirstOrDefaultAsync(a => a.Email == normalized);
            if (admin != null && !string.IsNullOrEmpty(password) &&
                _passwordHasher.VerifyHashedPassword(admin, admin.Password, password) != PasswordVerificationResult.Failed)
            {
                HttpContext.Session.SetString("AdminEmail", admin.Email);
                HttpContext.Session.SetString("AdminRole", admin.Role);
                return RedirectToAction("Index");
            }
            ViewBag.Error = "Invalid email or password.";
            return View(new Admin { FullName = "", Email = normalized, Password = "" });
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        // ---------- Dashboard ----------
        public async Task<IActionResult> Index()
        {
            if (Guard() is { } guard) return guard;

            ViewBag.TotalUsers = await _context.User.CountAsync();
            ViewBag.TotalOrders = await _context.Order.CountAsync();
            ViewBag.TotalPhotos = await _context.PhotoOrderItem.CountAsync();
            // Sum in memory: SQLite cannot aggregate decimal columns server-side.
            ViewBag.TotalRevenue = (await _context.Order
                .Where(o => o.Status != "Cancelled")
                .Select(o => o.TotalAmount).ToListAsync()).Sum();
            ViewBag.RecentUsers = await _context.User.OrderByDescending(u => u.Id).Take(5).ToListAsync();
            ViewBag.RecentOrders = await _context.Order
                .OrderByDescending(o => o.OrderDate).Take(5).Include(o => o.User).ToListAsync();
            return View();
        }

        // ---------- Orders ----------
        public async Task<IActionResult> AllOrders()
        {
            if (Guard() is { } guard) return guard;

            var orders = await _context.Order
                .Include(o => o.PhotoOrderItems)
                .Include(o => o.User)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders.Select(o => new AdminOrderViewModel
            {
                OrderId = o.Id,
                UserEmail = o.User.Email,
                PaymentMethod = o.PaymentMethod,
                ShippingAddress = o.ShippingAddress,
                Status = o.Status,
                OrderDate = o.OrderDate,
                TotalAmount = o.TotalAmount,
                PhotoOrderItems = o.PhotoOrderItems
            }).ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, string newStatus)
        {
            if (Guard() is { } guard) return guard;
            if (!OrderStatuses.Contains(newStatus)) return BadRequest("Unknown order status.");

            var order = await _context.Order.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return NotFound();

            order.Status = newStatus;
            await _context.SaveChangesAsync();
            TempData["Message"] = $"Order #{order.Id} marked as {newStatus}.";
            return RedirectToAction("AllOrders");
        }

        public async Task<IActionResult> VerifyPayment(int orderId)
        {
            if (Guard() is { } guard) return guard;

            var order = await _context.Order.Include(o => o.User)
                .FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return NotFound();

            // Only masked card details are ever shown. Full card numbers and
            // CVVs are not stored by this application.
            ViewBag.MaskedCard = string.IsNullOrEmpty(order.CreditCardNumber)
                ? "No card on file (branch payment or legacy order)."
                : order.CreditCardNumber.StartsWith("****")
                    ? order.CreditCardNumber
                    : "Card on file (legacy record — full number is not displayed).";
            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPayment(int id)
        {
            if (Guard() is { } guard) return guard;

            var order = await _context.Order.Include(o => o.User)
                .FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            order.Status = "Paid";
            await _context.SaveChangesAsync();

            var sent = await _email.TrySendAsync(order.User.Email,
                $"Online Images Hub — Order #{order.Id} payment confirmed",
                $"<h3>Thank you for your payment!</h3>" +
                $"<p>Your order <strong>#{order.Id}</strong> has been marked as <strong>Paid</strong>.</p>" +
                $"<p>Total amount: <strong>PKR {order.TotalAmount:0.00}</strong></p>" +
                $"<p>We will now process and deliver your photo prints.</p>" +
                $"<p>Best regards,<br/>Online Images Hub</p>");

            TempData["Message"] = sent
                ? $"Order #{order.Id} marked Paid and the customer was emailed."
                : $"Order #{order.Id} marked Paid. (Email skipped: SMTP is not configured.)";
            return RedirectToAction("AllOrders");
        }

        // ---------- Pricing ----------
        public async Task<IActionResult> ManagePrintSizes()
        {
            if (Guard() is { } guard) return guard;
            return View((await _context.PrintSizePrice.ToListAsync()).OrderBy(p => p.Price).ToList());
        }

        public IActionResult CreatePrintSize()
        {
            if (Guard() is { } guard) return guard;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePrintSize(PrintSizePrice printSize)
        {
            if (Guard() is { } guard) return guard;
            printSize.Size = (printSize.Size ?? string.Empty).Trim();
            if (ModelState.IsValid &&
                await _context.PrintSizePrice.AnyAsync(p => p.Size == printSize.Size))
                ModelState.AddModelError("Size", "This print size already exists. Edit its price instead.");

            if (!ModelState.IsValid) return View(printSize);
            _context.PrintSizePrice.Add(printSize);
            await _context.SaveChangesAsync();
            TempData["Message"] = $"Pricing added: {printSize.Size} at PKR {printSize.Price:0.00}.";
            return RedirectToAction("ManagePrintSizes");
        }

        public async Task<IActionResult> EditPrintSize(int? id)
        {
            if (Guard() is { } guard) return guard;
            if (id == null) return NotFound();
            var size = await _context.PrintSizePrice.FindAsync(id);
            return size == null ? NotFound() : View(size);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPrintSize(int id, PrintSizePrice updatedSize)
        {
            if (Guard() is { } guard) return guard;
            if (id != updatedSize.Id) return NotFound();
            updatedSize.Size = (updatedSize.Size ?? string.Empty).Trim();
            if (ModelState.IsValid &&
                await _context.PrintSizePrice.AnyAsync(p => p.Size == updatedSize.Size && p.Id != id))
                ModelState.AddModelError("Size", "Another pricing row already uses this size.");

            if (!ModelState.IsValid) return View(updatedSize);
            _context.Update(updatedSize);
            await _context.SaveChangesAsync();
            TempData["Message"] = $"Pricing updated: {updatedSize.Size} at PKR {updatedSize.Price:0.00}.";
            return RedirectToAction("ManagePrintSizes");
        }

        [HttpPost, ActionName("DeletePrintSize")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePrintSizeConfirmed(int id)
        {
            if (Guard() is { } guard) return guard;
            var size = await _context.PrintSizePrice.FindAsync(id);
            if (size != null)
            {
                _context.PrintSizePrice.Remove(size);
                await _context.SaveChangesAsync();
                TempData["Message"] = $"Pricing removed for size {size.Size}.";
            }
            return RedirectToAction("ManagePrintSizes");
        }

        // ---------- Users ----------
        public async Task<IActionResult> Users()
        {
            if (Guard() is { } guard) return guard;
            return View(await _context.User.OrderBy(u => u.Id).ToListAsync());
        }

        public async Task<IActionResult> EditUser(int? id)
        {
            if (Guard() is { } guard) return guard;
            if (id == null) return NotFound();
            var user = await _context.User.FindAsync(id);
            return user == null ? NotFound() : View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(int id, string fullName, string email, string role)
        {
            if (Guard() is { } guard) return guard;
            var user = await _context.User.FindAsync(id);
            if (user == null) return NotFound();

            var normalized = Normalize(email);
            if (string.IsNullOrWhiteSpace(fullName) || !normalized.Contains('@') ||
                await _context.User.AnyAsync(u => u.Email == normalized && u.Id != id))
            {
                ModelState.AddModelError("", "Please enter a valid name and an unused email address.");
                return View(user);
            }

            user.FullName = fullName.Trim();
            user.Email = normalized;
            user.Role = role == "Admin" ? "Admin" : "User";
            await _context.SaveChangesAsync();
            TempData["Message"] = $"User {user.Email} updated.";
            return RedirectToAction("Users");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int id)
        {
            if (Guard() is { } guard) return guard;
            var user = await _context.User.FindAsync(id);
            if (user != null)
            {
                var orders = await _context.Order.Include(o => o.PhotoOrderItems)
                    .Where(o => o.UserId == user.Id).ToListAsync();
                _context.Order.RemoveRange(orders);
                _context.User.Remove(user);
                await _context.SaveChangesAsync();
                TempData["Message"] = $"User {user.Email} and their orders were deleted.";
            }
            return RedirectToAction("Users");
        }
    }
}
