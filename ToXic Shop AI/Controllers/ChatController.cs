using Microsoft.AspNetCore.Mvc;
using MyApp.AI.Models;
using MyApp.AI.Services;

namespace MyApp.AI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IGroqService _groq;
    private readonly ILogger<ChatController> _logger;

    public ChatController(IGroqService groq, ILogger<ChatController> logger)
    {
        _groq = groq;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/chat
    /// Отправить сообщение / команду AI-модели
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ChatResponse>> Post([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new ChatResponse { Success = false, Error = "Message is required" });

        _logger.LogInformation("Chat request: {Message}", request.Message);

        var response = await _groq.ChatAsync(request);

        if (!response.Success)
            return StatusCode(500, response);

        return Ok(response);
    }

    /// <summary>
    /// GET /api/chat/health
    /// Проверка что AI API жив
    /// </summary>
    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok", timestamp = DateTime.UtcNow });
}
