using e_project.Services;
using Microsoft.AspNetCore.Mvc;

namespace e_project.Controllers
{
    public class AssistantController : Controller
    {
        private readonly PrintAssistantService _assistant;

        public AssistantController(PrintAssistantService assistant) => _assistant = assistant;

        public record AskRequest(string? Question);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ask([FromBody] AskRequest request)
        {
            var reply = await _assistant.AnswerAsync(request?.Question, HttpContext.Session.GetString("UserEmail"));
            return Json(new { answer = reply.Answer, suggestions = reply.Suggestions });
        }
    }
}
