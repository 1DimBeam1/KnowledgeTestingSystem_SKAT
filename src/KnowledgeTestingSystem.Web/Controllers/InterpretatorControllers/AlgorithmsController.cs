using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.Data.Models;
using InterpretatorService.DTOs;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace InterpretatorService.Controllers;

/// <summary>
/// Контроллер для CRUD операций с алгоритмами.
/// Содержит: upload, get source, update name, delete, create, update, list, info, difficulty.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AlgorithmsController : ControllerBase
{
    private readonly KnowledgeTestingDbContext _dbContext;
    private readonly ILogger<AlgorithmsController> _logger;
    private const string StorageDirectory = "/code_files";
    private readonly string _debugLogPath = "/code_files/debug.txt";

    public AlgorithmsController(KnowledgeTestingDbContext dbContext, ILogger<AlgorithmsController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;

        if (!Directory.Exists(StorageDirectory))
        {
            Console.WriteLine($"Creating directory: {StorageDirectory}");
            Directory.CreateDirectory(StorageDirectory);
        }
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload([FromForm] UploadCodeRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.AlgoName))
            {
                string error = "Название алгоритма не указано.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Error: {error}\n");
                return BadRequest(error);
            }

            if (request.CodeFile == null || request.CodeFile.Length == 0)
            {
                string error = "Файл кода .cs не предоставлен или пуст.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Error: {error}\n");
                return BadRequest(error);
            }

            if (!request.CodeFile.FileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                string error = "Файл кода должен иметь расширение .cs.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Error: {error}\n");
                return BadRequest(error);
            }

            if (await _dbContext.Algorithms.AnyAsync(a => a.AlgoName == request.AlgoName))
            {
                string error = $"Алгоритм с именем '{request.AlgoName}' уже существует.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Error: {error}\n");
                return BadRequest(error);
            }

            int algoId = 0;
            string codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");

            var algorithm = new Algorithm
            {
                SrcPath = StorageDirectory,
                PseudoCode = "",
                AlgoName = request.AlgoName
            };

            _dbContext.Algorithms.Add(algorithm);
            await _dbContext.SaveChangesAsync();

            algoId = algorithm.AlgoId;

            codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");

            using (var codeStream = new FileStream(codeFilePath, FileMode.Create, FileAccess.Write))
            {
                await request.CodeFile.CopyToAsync(codeStream);
            }

            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Successfully uploaded algorithm: algo_id={algoId}, name={request.AlgoName}, code_path={codeFilePath}\n");

            return Ok(new { algo_id = algoId });
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][Upload] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при загрузке алгоритма: {ex.Message}");
        }
    }

    [HttpGet("{algoId}/source")]
    public async Task<IActionResult> GetSourceFileAlgorithm(int algoId)
    {
        try
        {
            var algorithm = await _dbContext.Algorithms.FirstOrDefaultAsync(a => a.AlgoId == algoId);
            if (algorithm == null)
            {
                string error = $"Алгоритм с ID {algoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][GetSourceFileAlgorithm] Error: {error}\n");
                return NotFound(error);
            }

            string filePath = Path.Combine(StorageDirectory, $"{algoId}.cs");

            if (!System.IO.File.Exists(filePath))
            {
                string error = $"Файл алгоритма {filePath} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][GetSourceFileAlgorithm] Error: {error}\n");
                return NotFound(error);
            }

            var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][GetSourceFileAlgorithm] Successfully retrieved file: algo_id={algoId}, path={filePath}\n");

            return File(fileStream, "text/plain", $"{algoId}.cs");
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][GetSourceFileAlgorithm] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при получении файла: {ex.Message}");
        }
    }

    [HttpPut("{algoId}/name")]
    public async Task<IActionResult> UpdateAlgorithmName(int algoId, [FromBody] string newName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                string error = "Новое название алгоритма не указано.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][UpdateAlgorithmName] Error: {error}\n");
                return BadRequest(error);
            }

            var algorithm = await _dbContext.Algorithms.FirstOrDefaultAsync(a => a.AlgoId == algoId);
            if (algorithm == null)
            {
                string error = $"Алгоритм с ID {algoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][UpdateAlgorithmName] Error: {error}\n");
                return NotFound(error);
            }

            if (await _dbContext.Algorithms.AnyAsync(a => a.AlgoName == newName && a.AlgoId != algoId))
            {
                string error = $"Алгоритм с именем '{newName}' уже существует.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][UpdateAlgorithmName] Error: {error}\n");
                return BadRequest(error);
            }

            algorithm.AlgoName = newName;
            await _dbContext.SaveChangesAsync();

            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][UpdateAlgorithmName] Successfully updated name: algo_id={algoId}, new_name={newName}\n");

            return Ok("Название алгоритма успешно обновлено.");
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][UpdateAlgorithmName] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при обновлении названия: {ex.Message}");
        }
    }

    [HttpDelete("{algoId}")]
    public async Task<IActionResult> DeleteAlgorithm(int algoId)
    {
        try
        {
            var algorithm = await _dbContext.Algorithms.FirstOrDefaultAsync(a => a.AlgoId == algoId);
            if (algorithm == null)
            {
                string error = $"Алгоритм с ID {algoId} не найден.";
                await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][DeleteAlgorithm] Error: {error}\n");
                return NotFound(error);
            }

            string codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");

            _dbContext.Algorithms.Remove(algorithm);
            await _dbContext.SaveChangesAsync();

            if (System.IO.File.Exists(codeFilePath))
            {
                System.IO.File.Delete(codeFilePath);
            }

            if (System.IO.File.Exists(Path.Combine(StorageDirectory, $"{algoId}.jpg")))
            {
                System.IO.File.Delete(Path.Combine(StorageDirectory, $"{algoId}.jpg"));
            }

            if (System.IO.File.Exists(Path.Combine(StorageDirectory, $"{algoId}.jpeg")))
            {
                System.IO.File.Delete(Path.Combine(StorageDirectory, $"{algoId}.jpeg"));
            }

            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][DeleteAlgorithm] Successfully deleted algorithm: algo_id={algoId}, code_path={codeFilePath}\n");

            return Ok("Алгоритм успешно удалён.");
        }
        catch (Exception ex)
        {
            await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][DeleteAlgorithm] Error: {ex.Message}\n");
            return StatusCode(500, $"Ошибка при удалении алгоритма: {ex.Message}");
        }
    }

    [HttpGet("algorithms")]
    public async Task<IActionResult> GetAllAlgorithms()
    {
        try
        {
            var algorithms = await _dbContext.Algorithms
                .OrderBy(a => a.AlgoName)
                .Select(a => new AlgorithmListItemDto
                {
                    AlgoId = a.AlgoId,
                    AlgoName = a.AlgoName
                })
                .ToListAsync();

            await LogSuccess($"[GetAllAlgorithms] Найдено {algorithms.Count} алгоритмов");
            return Ok(algorithms);
        }
        catch (Exception ex)
        {
            await LogError($"[GetAllAlgorithms] Ошибка: {ex.Message}\nStackTrace: {ex.StackTrace}\n");
            return StatusCode(500, $"Server error: {ex.Message}");
        }
    }

    [HttpGet("{algoId}/info")]
    public async Task<IActionResult> GetAlgorithmInfo(int algoId)
    {
        try
        {
            var algorithm = await _dbContext.Algorithms
                .FirstOrDefaultAsync(a => a.AlgoId == algoId);

            if (algorithm == null)
            {
                await LogError($"[GetAlgorithmInfo] Алгоритм с ID {algoId} не найден.");
                return NotFound($"Алгоритм с ID {algoId} не найден.");
            }

            await LogSuccess($"[GetAlgorithmInfo] Успешно получена информация для AlgoId {algoId}.");
            return Ok(algorithm);
        }
        catch (Exception ex)
        {
            await LogError($"[GetAlgorithmInfo] Ошибка для AlgoId {algoId}: {ex.Message}\nStackTrace: {ex.StackTrace}");
            return StatusCode(500, $"Внутренняя ошибка сервера: {ex.Message}");
        }
    }

    [HttpGet("algorithm-difficulty")]
    public async Task<IActionResult> GetAlgorithmDifficulty(int algoId)
    {
        try
        {
            var tests = await _dbContext.Tests
                .Where(t => t.AlgoId == algoId)
                .ToListAsync();

            if (!tests.Any())
            {
                await LogError($"No tests found for algoId={algoId}");
                return BadRequest("No tests found for this algorithm.");
            }

            float algorithmDifficulty = tests.Average(t => t.Difficult);
            await LogSuccess($"Algorithm difficulty calculated for algoId={algoId}: {algorithmDifficulty}");

            return Ok(new { AlgoId = algoId, Difficulty = algorithmDifficulty });
        }
        catch (Exception ex)
        {
            await LogError($"Exception in GetAlgorithmDifficulty: {ex.Message}");
            return StatusCode(500, $"Internal server error: {ex.Message}");
        }
    }

    private async Task LogError(string message)
    {
        await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][AlgorithmsController] Error: {message}\n");
    }

    private async Task LogSuccess(string message)
    {
        await System.IO.File.AppendAllTextAsync(_debugLogPath, $"[{DateTime.Now}][AlgorithmsController] Success: {message}\n");
    }
}
