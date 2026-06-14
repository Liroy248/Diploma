using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shop.Controllers.Models;
using Shop.Data;
using Shop.Services;

namespace Shop.Controllers;

[AllowAnonymous]
public class ChatController : Controller
{
    private readonly IAiClientService _ai;
    private readonly ILogger<AccountController> _logger;
    private readonly eComerceDbContext _db;

    public ChatController( ILogger<AccountController> logger, IAiClientService ai, eComerceDbContext db)
    {
        _ai = ai;
        _logger = logger;
        _db = db;
    }

    // GET /Chat — страница чата
    public IActionResult Index() => View();

    // POST /Chat/Send — AJAX endpoint
    [HttpPost]
    public async Task<IActionResult> Send([FromBody] SendMessageRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Message is required" });

        var response = await _ai.SendMessageAsync(request.Message, request.History);
        return Json(response);
    }
    // POST /Chat/StructurePetNotes
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> StructurePetNotes([FromBody] StructurePetNotesRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Notes))
            return BadRequest(new { success = false, error = "Нотатки порожні" });

        var systemPrompt = """
    You are a helpful assistant for a pet store app.
    The user will give you free-form notes about their pet.
    Your task is to analyze the text and structure it into logical categories
    that YOU determine based on the content.
    
    ALWAYS respond in valid JSON with this exact structure:
    {
      "type": "answer",
      "text": "structured text here"
    }
    
    Rules for "text" field:
    - Determine categories yourself based on what information is present
    - Use relevant emoji for each category
    - Keep each point concise and clear
    - Respond in Ukrainian
    - Plain text only, no markdown, no JSON inside text
    - If something is unclear or ambiguous, interpret it charitably
    """;

        var response = await _ai.SendMessageAsync(request.Notes, null, systemPrompt);
        return Json(new { success = response.Success, text = response.Text, error = response.Error });
    }
    // Додай до ChatController.cs

    // POST /Chat/ProductRecommendation
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> ProductRecommendation([FromBody] ProductRecommendationRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.TechnicalDescription))
                return Json(new { success = false, error = "Опис товару відсутній" });

            // Отримуємо дані питомця з БД
            var pet = await _db.Pets.FirstOrDefaultAsync(p => p.PetID == request.PetID);
            if (pet == null)
                return Json(new { success = false, error = "Улюбленця не знайдено" });

            var petInfo = $"{pet.Name} ({pet.Species}" +
                (string.IsNullOrWhiteSpace(pet.Breed) ? "" : $", {pet.Breed}") +
                (pet.BirthDate.HasValue ? $", народ. {pet.BirthDate}" : "") +
                (pet.WeightKg.HasValue ? $", {pet.WeightKg} кг" : "") + ")";

            var notes = pet.NotesAiSummary ?? pet.Notes ?? "";

            var systemPrompt = "Ти консультант зоомагазину. Твоя задача — дати коротку персональну рекомендацію щодо товару для конкретного улюбленця.\n\n" +
                "Відповідай ТІЛЬКИ українською мовою.\n" +
                "Відповідь має бути короткою (3-5 речень), дружньою та конкретною.\n" +
                "Не вигадуй факти яких немає в описі товару.\n" +
                "Якщо товар не підходить для цього виду тварини — чесно скажи про це.\n" +
                "Не використовуй markdown, тільки звичайний текст.\n\n" +
                "ALWAYS respond in valid JSON with this exact structure:\n" +
                "{\n  \"type\": \"answer\",\n  \"text\": \"твоя рекомендація тут\"\n}";

            var message = $"Товар: {request.ProductName}\n" +
                $"Технічний опис: {request.TechnicalDescription}\n\n" +
                $"Улюбленець: {petInfo}\n" +
                (string.IsNullOrWhiteSpace(notes) ? "" : $"Нотатки: {notes}\n") +
                "\nДай рекомендацію чи підходить цей товар для цього улюбленця і чому.";

            var response = await _ai.SendMessageAsync(message, null, systemPrompt);
            return Json(new { success = response.Success, text = response.Text, error = response.Error });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ProductRecommendation error");
            return Json(new { success = false, error = ex.Message });
        }
    }

    public class ProductRecommendationRequest
    {
        public int PetID { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? TechnicalDescription { get; set; }
    }
    public class StructurePetNotesRequest
    {
        public string Notes { get; set; } = string.Empty;
    }
}

public class SendMessageRequest
{
    public string Message { get; set; } = string.Empty;
    public List<AiChatMessage> History { get; set; } = new();
}
