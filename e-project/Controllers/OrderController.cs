using e_project.Models;
using e_project.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace e_project.Controllers
{
    public class OrdersController : Controller
    {
        private const long MaxPhotoBytes = 10 * 1024 * 1024; // 10 MB per photo
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public OrdersController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        private async Task<List<PrintSizePrice>> PricesAsync() =>
            (await _context.PrintSizePrice.ToListAsync()).OrderBy(p => p.Price).ToList();

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserEmail")))
                return RedirectToAction("Login", "Users");

            ViewBag.Prices = await PricesAsync();
            return View(new OrderViewModel { Photos = new List<PhotoPrintSelection> { new() } });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(60 * 1024 * 1024)]
        public async Task<IActionResult> Create(OrderViewModel model)
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");
            var user = userEmail == null ? null
                : await _context.User.FirstOrDefaultAsync(u => u.Email == userEmail);
            if (user == null) return RedirectToAction("Login", "Users");

            // Keep only rows the customer actually filled in.
            model.Photos = (model.Photos ?? new List<PhotoPrintSelection>())
                .Where(p => p.PhotoFile != null && p.PhotoFile.Length > 0)
                .ToList();
            if (model.Photos.Count == 0)
                ModelState.AddModelError("", "Please upload at least one JPEG photo.");

            var prices = await PricesAsync();
            var priceBySize = prices.ToDictionary(p => p.Size, p => p.Price);

            foreach (var item in model.Photos)
            {
                var ext = Path.GetExtension(item.PhotoFile!.FileName).ToLowerInvariant();
                if ((ext != ".jpg" && ext != ".jpeg") || item.PhotoFile.ContentType != "image/jpeg")
                    ModelState.AddModelError("", $"\"{item.PhotoFile.FileName}\" is not a JPEG photo. Only .jpg / .jpeg files are accepted.");
                if (item.PhotoFile.Length > MaxPhotoBytes)
                    ModelState.AddModelError("", $"\"{item.PhotoFile.FileName}\" is larger than 10 MB.");
                if (string.IsNullOrWhiteSpace(item.PrintSize) || !priceBySize.ContainsKey(item.PrintSize))
                    ModelState.AddModelError("", $"Please choose a valid print size for \"{item.PhotoFile.FileName}\".");
                if (item.Quantity < 1 || item.Quantity > 100)
                    ModelState.AddModelError("", "Quantity per photo must be between 1 and 100.");
            }

            if (model.PaymentMethod == "CreditCard")
            {
                if (string.IsNullOrWhiteSpace(model.CardholderName) ||
                    string.IsNullOrWhiteSpace(model.CreditCardNumber) ||
                    string.IsNullOrWhiteSpace(model.CVV) ||
                    !model.ExpiryMonth.HasValue || !model.ExpiryYear.HasValue)
                {
                    ModelState.AddModelError("", "Please provide all credit card details.");
                }
                else if (new DateTime(model.ExpiryYear!.Value, model.ExpiryMonth!.Value, 1) <
                         new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1))
                {
                    ModelState.AddModelError("", "This card has expired. Please check the expiry date.");
                }
            }
            else if (model.PaymentMethod != "BranchPayment")
            {
                ModelState.AddModelError("", "Please select a payment method.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Prices = prices;
                if (model.Photos.Count == 0) model.Photos.Add(new PhotoPrintSelection());
                return View(model);
            }

            // Server-side pricing only: the browser total is never trusted.
            var order = new Order
            {
                UserId = user.Id,
                OrderDate = DateTime.Now,
                Status = "Pending",
                ShippingAddress = model.ShippingAddress.Trim(),
                PaymentMethod = model.PaymentMethod,
                // Only the last 4 digits are kept for payment verification.
                // The full card number and CVV are never stored.
                CardholderName = model.PaymentMethod == "CreditCard" ? model.CardholderName : null,
                CreditCardNumber = model.PaymentMethod == "CreditCard"
                    ? "**** **** **** " + model.CreditCardNumber![^4..]
                    : null,
                ExpiryMonth = model.PaymentMethod == "CreditCard" ? model.ExpiryMonth : null,
                ExpiryYear = model.PaymentMethod == "CreditCard" ? model.ExpiryYear : null,
                PhotoOrderItems = new List<PhotoOrderItem>()
            };

            _context.Order.Add(order);
            await _context.SaveChangesAsync(); // generates Order.Id for the upload folder

            var orderFolderName = "Order_" + order.Id;
            var orderFolderPath = Path.Combine(_env.WebRootPath, "uploads", "orders", orderFolderName);
            Directory.CreateDirectory(orderFolderPath);

            decimal totalAmount = 0;
            foreach (var item in model.Photos)
            {
                var fileName = Guid.NewGuid() + ".jpg";
                var filePath = Path.Combine(orderFolderPath, fileName);
                await using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await item.PhotoFile!.CopyToAsync(stream);
                }

                var itemTotal = priceBySize[item.PrintSize] * item.Quantity;
                totalAmount += itemTotal;
                order.PhotoOrderItems.Add(new PhotoOrderItem
                {
                    PhotoFilePath = $"/uploads/orders/{orderFolderName}/{fileName}",
                    PrintSize = item.PrintSize,
                    Quantity = item.Quantity,
                    TotalPrice = itemTotal
                });
            }

            order.TotalAmount = totalAmount;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Order #{order.Id} placed successfully! Total: PKR {totalAmount:0.00}. Track it below.";
            return RedirectToAction("MyOrders");
        }

        public async Task<IActionResult> MyOrders()
        {
            var email = HttpContext.Session.GetString("UserEmail");
            if (string.IsNullOrEmpty(email)) return RedirectToAction("Login", "Users");

            var user = await _context.User.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null) return RedirectToAction("Login", "Users");

            var orders = await _context.Order
                .Include(o => o.PhotoOrderItems)
                .Where(o => o.UserId == user.Id)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }
    }
}
