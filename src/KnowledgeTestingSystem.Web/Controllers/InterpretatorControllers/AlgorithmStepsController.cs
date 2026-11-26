using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.Data.Models;
using InterpretatorService.DTOs;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace InterpretatorService.Controllers;

/// <summary>
/// Контроллер для CRUD операций с шагами алгоритмов и отслеживаемыми переменными.
/// Содержит: load steps, load tracked variables, get steps, get variables.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AlgorithmStepsController : ControllerBase
{
    private readonly KnowledgeTestingDbContext _dbContext;
    private readonly ILogger<AlgorithmStepsController> _logger;
    private const string StorageDirectory = "/code_files";
    private readonly string _debugLogPath = "/code_files/debug.txt";

    public AlgorithmStepsController(KnowledgeTestingDbContext dbContext, ILogger<AlgorithmStepsController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;

        if (!Directory.Exists(StorageDirectory))
        {
            Console.WriteLine($"Creating directory: {StorageDirectory}");
            Directory.CreateDirectory(StorageDirectory);
        }
    }

    [HttpPost("steps")]
    public async Task<IActionResult> LoadAlgoSteps([FromBody] AlgoStepRequest request)
    {
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Description) || request.AlgoStep <= 0)
            {
                string error = "Описание шага, номер шага или данные запроса не указаны.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadAlgoSteps] Error: {error}\n");
                return BadRequest(error);
            }

            if (!await _dbContext.Algorithms.AnyAsync(a => a.AlgoId == request.AlgoId))
            {
                string error = $"Алгоритм с ID {request.AlgoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadAlgoSteps] Error: {error}\n");
                return NotFound(error);
            }

            if (await _dbContext.AlgorithmSteps.AnyAsync(s => s.AlgoId == request.AlgoId && s.AlgoStep == request.AlgoStep))
            {
                string error = $"Шаг {request.AlgoStep} для алгоритма {request.AlgoId} уже существует.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadAlgoSteps] Error: {error}\n");
                return BadRequest(error);
            }

            var algoStep = new AlgorithmStep
            {
                AlgoId = request.AlgoId,
                AlgoStep = request.AlgoStep,
                StepDescription = request.Description,
                Difficult = request.Difficult ?? 0.5f
            };

            _dbContext.AlgorithmSteps.Add(algoStep);
            await _dbContext.SaveChangesAsync();

            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadAlgoSteps] Successfully added step: algo_id={request.AlgoId}, step={request.AlgoStep}\n");

            return Ok(new { step = algoStep.AlgoStep });
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadAlgoSteps] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при добавлении шага: {ex.Message}");
        }
    }

    [HttpPost("{algoId}/tracked-variables")]
    public async Task<IActionResult> LoadTrackedVariables(int algoId, [FromBody] TrackVariableRequest request)
    {
        try
        {
            if (request == null || string.IsNullOrWhiteSpace(request.VarType) || string.IsNullOrWhiteSpace(request.VarName) || request.LineNumber <= 0 || request.AlgoStep <= 0)
            {
                string error = "Данные переменной, номер строки, тип, имя или шаг не указаны.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadTrackedVariables] Error: {error}\n");
                return BadRequest(error);
            }

            if (!await _dbContext.Algorithms.AnyAsync(a => a.AlgoId == algoId))
            {
                string error = $"Алгоритм с ID {algoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadTrackedVariables] Error: {error}\n");
                return NotFound(error);
            }

            if (!await _dbContext.AlgorithmSteps.AnyAsync(s => s.AlgoId == algoId && s.AlgoStep == request.AlgoStep))
            {
                string error = $"Шаг {request.AlgoStep} для алгоритма {algoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadTrackedVariables] Error: {error}\n");
                return NotFound(error);
            }

            var trackVariable = new TrackedVariable
            {
                LineNumber = request.LineNumber,
                VarType = request.VarType,
                VarName = request.VarName,
                AlgoStep = request.AlgoStep
            };

            _dbContext.Entry(trackVariable).Property("AlgoId").CurrentValue = algoId;
            _dbContext.TrackedVariables.Add(trackVariable);
            await _dbContext.SaveChangesAsync();

            var response = new
            {
                sequence = trackVariable.Sequence,
                line_number = trackVariable.LineNumber,
                var_type = trackVariable.VarType,
                var_name = trackVariable.VarName,
                algo_step = trackVariable.AlgoStep,
                algo_id = algoId
            };

            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadTrackedVariables] Successfully added variable: algo_id={algoId}, step={request.AlgoStep}, sequence={trackVariable.Sequence}\n");

            return Ok(response);
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][LoadTrackedVariables] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при добавлении переменной: {ex.Message}");
        }
    }

    [HttpGet("steps/{algoId}")]
    public async Task<IActionResult> GetAlgorithmSteps(int algoId)
    {
        try
        {
            var steps = await _dbContext.AlgorithmSteps
                .Where(v => v.AlgoId == algoId)
                .Select(v => new
                {
                    v.AlgoStep,
                    v.StepDescription,
                    v.Difficult,
                })
                .ToListAsync();

            return Ok(steps);
        }
        catch (Exception ex)
        {
            await LogError($"Exception in GetAlgorithmSteps: {ex.Message}");
            return StatusCode(500, $"Server error: {ex.Message}");
        }
    }

    [HttpGet("getVariables/{algoId}")]
    public async Task<IActionResult> GetTrackedVariables(int algoId)
    {
        try
        {
            var variables = await _dbContext.TrackedVariables
                .Where(v => v.AlgoId == algoId)
                .Select(v => new
                {
                    v.Sequence,
                    v.LineNumber,
                    v.VarName,
                    v.VarType,
                    v.AlgoStep
                })
                .ToListAsync();

            return Ok(variables);
        }
        catch (Exception ex)
        {
            await LogError($"Exception in GetTrackedVariables: {ex.Message}");
            return StatusCode(500, $"Server error: {ex.Message}");
        }
    }

    private async Task LogError(string message)
    {
        await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][AlgorithmStepsController] Error: {message}\n");
    }

    private async Task LogSuccess(string message)
    {
        await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][AlgorithmStepsController] Success: {message}\n");
    }
}
