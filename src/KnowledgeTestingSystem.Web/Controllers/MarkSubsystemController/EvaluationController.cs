using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.Services;
using Microsoft.Extensions.Logging;
using MarkSubsystem.DTO;

namespace MarkSubsystem.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EvaluationController : ControllerBase
{
    private readonly IEvaluationEngine _engine;
    private readonly KnowledgeTestingDbContext _context;
    private readonly ILogger<EvaluationController> _logger;

    public EvaluationController(
        IEvaluationEngine engine,
        KnowledgeTestingDbContext context,
        ILogger<EvaluationController> logger)
    {
        _engine = engine;
        _context = context;
        _logger = logger;
    }

    [HttpPost("upload")]
    public async Task<IActionResult> Upload([FromBody] EvaluationRequestDto request)
    {
        // Валидация входных данных
        if (request == null)
            return BadRequest(new EvaluationResponseDto
            {
                Errors = new() { new() { Message = "Request body is null." } }
            });

        if (request.Tests == null || !request.Tests.Any())
            return BadRequest(new EvaluationResponseDto
            {
                Errors = new() { new() { Message = "No tests provided." } }
            });

        if (request.UserId <= 0 || request.SessionId <= 0)
            return BadRequest(new EvaluationResponseDto
            {
                Errors = new() { new() { Message = "Invalid userId or sessionId." } }
            });

        // Валидация Type
        if (request.Type < 0 || request.Type > 1)
            return BadRequest(new EvaluationResponseDto
            {
                Errors = new() { new() { Message = "Invalid session type. Must be 0 (Training) or 1 (Testing)." } }
            });

        // Валидация тестов и переменных
        foreach (var test in request.Tests)
        {
            if (test.TestId <= 0)
            {
                return BadRequest(new EvaluationResponseDto
                {
                    Errors = new() { new() { Message = "Invalid test ID." } }
                });
            }
            if (test.Variables == null || !test.Variables.Any())
            {
                return BadRequest(new EvaluationResponseDto
                {
                    Errors = new() { new() { TestId = test.TestId, Message = "No variables provided for test." } }
                });
            }
            foreach (var variable in test.Variables)
            {
                if (string.IsNullOrWhiteSpace(variable.VariableName))
                {
                    return BadRequest(new EvaluationResponseDto
                    {
                        Errors = new() { new() { TestId = test.TestId, Message = "Variable name is empty." } }
                    });
                }
            }
        }

        try
        {
            var response = await _engine.EvaluateAsync(request);

            // Для Training (Type=0) возвращаем BadRequest если есть ошибки
            if (request.Type == 0 && response.Errors != null && response.Errors.Any())
                return BadRequest(response);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Evaluation failed for userId={UserId}, sessionId={SessionId}",
                request.UserId, request.SessionId);
            return StatusCode(500, new EvaluationResponseDto
            {
                Errors = new() { new() { Message = $"Internal error: {ex.Message}" } },
                Score = request.Type == 1 ? 0f : null
            });
        }
    }

    [HttpGet("get-user-mark/{sessionId}/{userId}")]
    public async Task<IActionResult> GetUserMarkBySessionId(int sessionId, int userId)
    {
        try
        {
            var grade = await _context.Grades
                .FirstOrDefaultAsync(g => g.UserId == userId && g.SessionId == sessionId);

            if (grade == null)
                return NotFound("No grade found for the specified user and session.");

            return Ok(new { Mark = grade.Mark });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching mark for userId={UserId}, sessionId={SessionId}",
                userId, sessionId);
            return StatusCode(500, $"Internal server error: {ex.Message}");
        }
    }

    [HttpGet("get-statistics/{sessionId}/{userId}")]
    public async Task<IActionResult> GetStatisticsForUser(int sessionId, int userId)
    {
        try
        {
            var solutions = await _context.SolutionsByUsers
                .Where(s => s.SessionId == sessionId && s.UserId == userId)
                .Join(_context.VariablesSolutionsByUsers,
                    s => new { s.TestId, s.OrderNumber, s.UserStep },
                    v => new { v.TestId, v.OrderNumber, v.UserStep },
                    (s, v) => new
                    {
                        s.TestId,
                        s.OrderNumber,
                        s.UserStep,
                        s.StepDifficult,
                        VariableName = v.VarName,
                        VariableValue = v.VarValue
                    })
                .GroupBy(x => new { x.TestId, x.OrderNumber, x.UserStep, x.StepDifficult })
                .Select(g => new UserSolutionNewDto
                {
                    TestId = g.Key.TestId,
                    Sequence = g.Key.OrderNumber,
                    Step = g.Key.UserStep,
                    StepDifficulty = g.Key.StepDifficult,
                    Variables = g.Select(v => new UserVariableDto
                    {
                        Name = v.VariableName,
                        Value = v.VariableValue
                    }).ToList()
                })
                .ToListAsync();

            if (!solutions.Any())
                return NotFound("No solutions found for the specified user and session.");

            return Ok(solutions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching statistics for userId={UserId}, sessionId={SessionId}",
                userId, sessionId);
            return StatusCode(500, $"Internal server error: {ex.Message}");
        }
    }
}

// DTO для статистики пользователя
public class UserSolutionNewDto
{
    public int TestId { get; set; }
    public int Sequence { get; set; }
    public int Step { get; set; }
    public float StepDifficulty { get; set; }
    public List<UserVariableDto> Variables { get; set; } = new();
}

public class UserVariableDto
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
