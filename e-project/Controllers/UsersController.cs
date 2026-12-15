using e_project.Models;
using e_project.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace e_project.Controllers
{
    public class UsersController : Controller
    {
        private readonly AppDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher = new();

        public UsersController(AppDbContext context) => _context = context;

        private static string Normalize(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

        // GET: Users/Create (Register)
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(User user)
        {
            user.Email = Normalize(user.Email);
            user.FullName = (user.FullName ?? string.Empty).Trim();
            user.Role = "User"; // role is never taken from the form

            if (ModelState.IsValid)
            {
                if (await _context.User.AnyAsync(u => u.Email == user.Email))
                {
                    ModelState.AddModelError("Email", "Email already registered. Please log in.");
                    return View(user);
                }

                user.Password = _passwordHasher.HashPassword(user, user.Password);
                user.ConfirmPassword = null;
                _context.User.Add(user);
                await _context.SaveChangesAsync();
                TempData["Message"] = "Account created. Please log in.";
                return RedirectToAction("Login");
            }
            return View(user);
        }

        public IActionResult Login() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var email = Normalize(model.Email);
                var user = await _context.User.FirstOrDefaultAsync(u => u.Email == email);
                if (user != null &&
                    _passwordHasher.VerifyHashedPassword(user, user.Password, model.Password) != PasswordVerificationResult.Failed)
                {
                    HttpContext.Session.SetString("UserEmail", user.Email);
                    HttpContext.Session.SetString("UserRole", user.Role);
                    HttpContext.Session.SetString("FullName", user.FullName);
                    return RedirectToAction("Index", "Home");
                }
                ModelState.AddModelError("", "Invalid email or password.");
            }
            return View(model);
        }

        public async Task<IActionResult> Profile()
        {
            var email = HttpContext.Session.GetString("UserEmail");
            if (email == null) return RedirectToAction("Login");
            var user = await _context.User.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null) return RedirectToAction("Login");
            return View(new ProfileViewModel { Email = user.Email, PasswordModel = new ChangePasswordViewModel() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ProfileViewModel model)
        {
            var email = HttpContext.Session.GetString("UserEmail");
            var user = email == null ? null : await _context.User.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null) return RedirectToAction("Login");

            model.Email = user.Email;
            if (!ModelState.IsValid) return View("Profile", model);

            if (_passwordHasher.VerifyHashedPassword(user, user.Password, model.PasswordModel.CurrentPassword)
                == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("PasswordModel.CurrentPassword", "Current password is incorrect.");
                return View("Profile", model);
            }

            user.Password = _passwordHasher.HashPassword(user, model.PasswordModel.NewPassword);
            await _context.SaveChangesAsync();
            TempData["Message"] = "Password changed successfully!";
            return RedirectToAction("Profile");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEmail(string newEmail)
        {
            var email = HttpContext.Session.GetString("UserEmail");
            var user = email == null ? null : await _context.User.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null) return RedirectToAction("Login");

            var normalized = Normalize(newEmail);
            if (normalized.Length == 0 || !normalized.Contains('@') ||
                await _context.User.AnyAsync(u => u.Email == normalized && u.Id != user.Id))
            {
                TempData["Message"] = "That email cannot be used. Please enter a valid, unused email address.";
                return RedirectToAction("Profile");
            }

            user.Email = normalized;
            await _context.SaveChangesAsync();
            HttpContext.Session.SetString("UserEmail", normalized);
            TempData["Message"] = "Email updated successfully!";
            return RedirectToAction("Profile");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccount()
        {
            var email = HttpContext.Session.GetString("UserEmail");
            var user = email == null ? null
                : await _context.User.FirstOrDefaultAsync(u => u.Email == email);
            if (user != null)
            {
                var orders = await _context.Order.Include(o => o.PhotoOrderItems)
                    .Where(o => o.UserId == user.Id).ToListAsync();
                _context.Order.RemoveRange(orders);
                _context.User.Remove(user);
                await _context.SaveChangesAsync();
                HttpContext.Session.Clear();
            }
            return RedirectToAction("Index", "Home");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}
