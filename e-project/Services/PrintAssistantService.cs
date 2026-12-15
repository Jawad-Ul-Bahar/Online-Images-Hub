using e_project.Models;
using Microsoft.EntityFrameworkCore;

namespace e_project.Services
{
    /// <summary>
    /// Online Images Hub print assistant.
    /// Retrieval/rule-based assistant (no external LLM, no API key, no paid service):
    /// it answers from the live print-size pricing table and, when a customer is
    /// signed in, from that customer's own latest order status.
    /// </summary>
    public class PrintAssistantService
    {
        private readonly AppDbContext _context;

        public PrintAssistantService(AppDbContext context) => _context = context;

        public record AssistantReply(string Answer, string[] Suggestions);

        private static readonly string[] DefaultSuggestions =
            { "What are your prices?", "How do I order prints?", "How can I pay?", "Track my order" };

        public async Task<AssistantReply> AnswerAsync(string? question, string? userEmail)
        {
            var q = (question ?? string.Empty).Trim().ToLowerInvariant();
            if (q.Length == 0)
                return new AssistantReply("Ask me about print sizes, prices, uploading photos, payment, or your order status.", DefaultSuggestions);

            bool Has(params string[] words) => words.Any(w => q.Contains(w));

            if (Has("price", "cost", "rate", "charge", "size", "4x6", "5x7", "8x10", "how much"))
            {
                var prices = (await _context.PrintSizePrice.ToListAsync()).OrderBy(p => p.Price).ToList();
                if (prices.Count == 0)
                    return new AssistantReply("Print pricing is being updated right now. Please check the Order page in a little while.", DefaultSuggestions);
                var lines = string.Join("\n", prices.Select(p => $"• {p.Size} — PKR {p.Price:0.00} per print"));
                return new AssistantReply(
                    $"Here are the current print prices (live from our pricing table):\n{lines}\nTotal = price × quantity for each photo, calculated automatically on the order form.",
                    new[] { "How do I order prints?", "What photo format do you accept?", "How can I pay?" });
            }

            if (Has("track", "status", "where is my order", "my order", "delivered", "shipped"))
            {
                if (string.IsNullOrEmpty(userEmail))
                    return new AssistantReply("Please log in first, then open My Orders to see every order and its status (Pending → Paid → Processing → Shipped → Delivered). I can also read your latest status here once you are signed in.",
                        new[] { "How do I order prints?", "What are your prices?" });
                var user = await _context.User.FirstOrDefaultAsync(u => u.Email == userEmail);
                var latest = user == null ? null : await _context.Order
                    .Where(o => o.UserId == user.Id)
                    .OrderByDescending(o => o.OrderDate)
                    .FirstOrDefaultAsync();
                if (latest == null)
                    return new AssistantReply("You have not placed an order yet. Use Order Now to upload your first photo.", DefaultSuggestions);
                return new AssistantReply(
                    $"Your latest order is #{latest.Id}, placed on {latest.OrderDate:dd MMM yyyy}. Status: {latest.Status}. Total: PKR {latest.TotalAmount:0.00}. Full details are on the My Orders page.",
                    new[] { "What are your prices?", "How can I pay?" });
            }

            if (Has("pay", "payment", "card", "branch", "cash"))
                return new AssistantReply(
                    "Two payment options at checkout:\n• Credit Card — enter card details on the order form; only the last 4 digits are kept for verification, never the full number or CVV.\n• Branch Payment — place the order online and pay at the branch.\nAn admin verifies payment and marks the order Paid.",
                    new[] { "What are your prices?", "Track my order" });

            if (Has("upload", "format", "jpeg", "jpg", "png", "file", "photo quality", "resolution"))
                return new AssistantReply(
                    "Upload JPEG photos (.jpg / .jpeg), up to 10 MB each. For sharp prints use the original photo, not a screenshot: roughly 1200×1800 px or larger for 4x6, and larger still for 8x10. You can add multiple photos in one order, each with its own size and quantity.",
                    new[] { "How do I order prints?", "What are your prices?" });

            if (Has("order", "how do i", "how to", "buy", "print my"))
                return new AssistantReply(
                    "Ordering takes four steps:\n1. Register / log in.\n2. Open Order Now and upload your JPEG photo(s).\n3. Pick a print size and quantity for each photo — the total updates live.\n4. Add your shipping address, choose Credit Card or Branch Payment, and place the order.\nThen track it anytime under My Orders.",
                    new[] { "What are your prices?", "What photo format do you accept?", "Track my order" });

            if (Has("deliver", "shipping", "address", "home"))
                return new AssistantReply(
                    "Prints are delivered to the shipping address you enter at checkout. Please write a complete address (house/street, area, city) so delivery is not delayed. Order progress is visible under My Orders.",
                    new[] { "Track my order", "How do I order prints?" });

            if (Has("register", "account", "sign up", "login", "log in", "password"))
                return new AssistantReply(
                    "Create a free account from Register (name, email, strong password), then log in to place and track orders. You can update your email or password anytime from My Profile.",
                    new[] { "How do I order prints?", "What are your prices?" });

            if (Has("admin", "manage", "dashboard"))
                return new AssistantReply(
                    "The admin panel (orders, users, and print pricing) is for the Online Images Hub team only and needs an admin login.",
                    DefaultSuggestions);

            if (Has("hello", "hi", "salam", "hey"))
                return new AssistantReply("Hello! I am the Online Images Hub print assistant. Ask me about sizes, prices, uploading, payment, or your order status.", DefaultSuggestions);

            if (Has("thank", "shukriya"))
                return new AssistantReply("You are welcome! Happy printing.", DefaultSuggestions);

            return new AssistantReply(
                "I can help with print sizes and prices, uploading photos, how to order, payment options, delivery, and order status. Try one of the suggestions below.",
                DefaultSuggestions);
        }
    }
}
