using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using InterpretatorService.Interfaces;
using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.ViewModels;

namespace KnowledgeTestingSystem.Web.Services
{
    // Модель для шага отслеживания
    public class TrackingStepViewModel
    {
        public Guid Id { get; set; } = Guid.NewGuid(); // Для @key и удаления
        public int StepNumber { get; set; } // Порядковый номер шага (1, 2, 3...)
        public string Description { get; set; } = "";
        [Range(1, int.MaxValue, ErrorMessage = "Номер строки должен быть положительным")]
        public int LineNumberInCode { get; set; } = 1;
        [Required(ErrorMessage = "Укажите хотя бы одну переменную")]
        public string VariablesToTrackRaw { get; set; } = ""; // Строка "var1, var2, arr[i]"
        public List<string> GetVariableList() =>
            VariablesToTrackRaw?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() ?? new List<string>();
    }

    // Модель для входных переменных
    public class InputValueSetupViewModel
    {
        public Guid Id { get; set; } = Guid.NewGuid(); // Для @key
        public int PseudoCodeLine { get; set; } = 1; // Строка в псевдокоде
        [Range(1, int.MaxValue, ErrorMessage = "Номер строки должен быть > 0")]
        public int LineNumberInCode { get; set; } = 1;
        [Required(ErrorMessage = "Укажите имя переменной")]
        public string VariableName { get; set; } = ""; // Теперь одна переменная на строку для простоты UI
        public string? Description { get; set; } // Опциональное описание
        [Range(0, 1, ErrorMessage = "Сложность должна быть от 0 до 1")]
        public float Difficult { get; set; } = 0.5f;
    }

    // DTO для ответа от /api/code/list
    public class CodeFileIdsResponse
    {
        [JsonPropertyName("codeIds")]
        public List<int>? CodeIds { get; set; }
    }

    // DTO для элемента списка алгоритмов (должен соответствовать AlgorithmListItemDto из API)
    public class AlgorithmListItemClientDto
    {
        [JsonPropertyName("algoId")]
        public int AlgoId { get; set; }

        [JsonPropertyName("algorithmName")]
        public string? AlgorithmName { get; set; }
    }

    // DTO для ответа от /api/code/{algoId}/info (соответствует Models.Algorithm на API)
    public class ClientAlgorithmModelDto
    {
        [JsonPropertyName("algoId")]
        public int AlgoId { get; set; }

        [JsonPropertyName("algoPath")] // Имя поля в JSON от API
        public string? AlgoPath { get; set; }

        [JsonPropertyName("pseudoCode")]  // Имя поля в JSON от API
        public string? PseudoCode { get; set; }

        [JsonPropertyName("algorithmName")] // Имя поля в JSON от API
        public string? AlgorithmName { get; set; }
    }

    // DTO для ответа от /api/code/steps/{algoId}
    public class ClientApiAlgoStepDto // Соответствует тому, что возвращает ваш /steps/{algoId}
    {
        [JsonPropertyName("step")] // Убедитесь, что имена свойств совпадают с JSON от API
        public int Step { get; set; }
        [JsonPropertyName("description")]
        public string? Description { get; set; }
        [JsonPropertyName("difficult")]
        public float Difficult { get; set; }
    }

    // DTO для ответа от /api/code/getVariables/{algoId}
    public class ClientApiTrackVariableDto // Соответствует тому, что возвращает ваш /getVariables/{algoId}
    {
        [JsonPropertyName("sequence")]
        public int Sequence { get; set; }
        [JsonPropertyName("lineNumber")]
        public int LineNumber { get; set; }
        [JsonPropertyName("varName")]
        public string? VarName { get; set; }
        [JsonPropertyName("varType")]
        public string? VarType { get; set; }
        [JsonPropertyName("step")]
        public int Step { get; set; }
    }

    // DTO для запроса на временное выполнение (соответствует CodeRequestDto на API)
    public class ClientCodeExecutionRequestDto
    {
        public string Language { get; set; } = "cs";
        public string Code { get; set; }
        public int Timeout { get; set; } = 20; // Соответствует значению по умолчанию в CodeRequestDto
    }

    // DTO для ответа от временного выполнения (соответствует CodeResponseDto на API)
    public class ClientCodeExecutionResponseDto
    {
        [JsonPropertyName("output")]
        public string? Output { get; set; }
        [JsonPropertyName("error")]
        public string? Error { get; set; }
        [JsonPropertyName("warning")]
        public string? Warning { get; set; }
        [JsonPropertyName("executionTime")]
        public long ExecutionTime { get; set; }
        [JsonPropertyName("isSuccessful")]
        public bool IsSuccessful { get; set; }
    }

    // DTO для шага (входные данные или отслеживание), как для отправки, так и для получения.
    // Соответствует AlgorithmStepDetailDto на API.
    public class ClientAlgorithmStepDetailDto
    {
        [JsonPropertyName("stepNumber")]
        public int StepNumber { get; set; }
        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;
        [JsonPropertyName("lineNumber")]
        public int LineNumber { get; set; }
        [JsonPropertyName("variables")]
        public List<string> Variables { get; set; } = new List<string>();
        [JsonPropertyName("varType")]
        public string? VarType { get; set; }
        [JsonPropertyName("difficult")]
        public float? Difficult { get; set; }
    }

    // DTO для полной информации об алгоритме для редактора
    public class ClientAlgorithmEditorBundleDto
    {
        [JsonPropertyName("algoId")]
        public int AlgoId { get; set; }
        [JsonPropertyName("algorithmName")]
        public string? AlgorithmName { get; set; }
        [JsonPropertyName("pseudoCode")]
        public string? PseudoCode { get; set; }
        [JsonPropertyName("codeContent")]
        public string? CodeContent { get; set; }
        [JsonPropertyName("allConfiguredSteps")]
        public List<ClientAlgorithmStepDetailDto> AllConfiguredSteps { get; set; } = new List<ClientAlgorithmStepDetailDto>();
    }

    // DTO для ответа при создании
    public class ClientCreateAlgorithmResponseDto
    {
        [JsonPropertyName("algoId")]
        public int AlgoId { get; set; }
    }

    public class TestDto
    {
        [JsonPropertyName("algoId")]
        public int AlgoId { get; set; }

        [JsonPropertyName("testId")]
        public int TestId { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("testName")]
        public string? TestName { get; set; }

        [JsonPropertyName("difficult")]
        public float Difficult { get; set; } = 0.5f;

        [JsonPropertyName("solvedCount")]
        public int SolvedCount { get; set; } = 0;

        [JsonPropertyName("unsolvedCount")]
        public int UnsolvedCount { get; set; } = 0;
    }

    public class InputTestDataDto
    {
        [JsonPropertyName("testId")]
        public int TestId { get; set; }

        [JsonPropertyName("varName")]
        public string? VarName { get; set; }

        [JsonPropertyName("varValue")]
        public string? VarValue { get; set; }

        [JsonPropertyName("varType")]
        public string? VarType { get; set; }

        [JsonPropertyName("lineNumber")]
        public int LineNumber { get; set; }
    }

    public class TestDetailsDto
    {
        [JsonPropertyName("test")]
        public TestDto Test { get; set; }

        [JsonPropertyName("algorithm")]
        public ClientAlgorithmModelDto Algorithm { get; set; }

        [JsonPropertyName("inputTestData")]
        public List<InputTestDataDto> InputTestData { get; set; }

        [JsonPropertyName("algoSteps")]
        public List<ClientApiAlgoStepDto> AlgoSteps { get; set; }
    }

    public class VariableUpdateDto
    {
        public int LineNumber { get; set; }
        public string VariableName { get; set; }
        public string Value { get; set; }
    }

    public class CreateTestResponseDto
    {
        public int TestId { get; set; }
    }

    public class AlgorithmApiService
    {
        private readonly KnowledgeTestingDbContext _context;
        private readonly IInterpreterService _interpreterService;
        private readonly IReferenceValueService _referenceValueService;
        private readonly ILogger<AlgorithmApiService> _logger;

        private static readonly string StorageDirectory = Path.Combine(
            Directory.GetCurrentDirectory(), "code_files");

        public AlgorithmApiService(
            KnowledgeTestingDbContext context,
            IInterpreterService interpreterService,
            IReferenceValueService referenceValueService,
            ILogger<AlgorithmApiService> logger)
        {
            _context = context;
            _interpreterService = interpreterService;
            _referenceValueService = referenceValueService;
            _logger = logger;
        }

        // Метод для получения списка ID файлов (заменён с GET /api/code/list)
        public async Task<List<int>?> GetAlgorithmIdsAsync()
        {
            try
            {
                var ids = await _context.Algorithms.Select(a => a.AlgoId).ToListAsync();
                _logger.LogInformation($"Fetched {ids.Count} algorithm IDs");
                return ids;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting algorithm IDs");
                return null;
            }
        }

        // Метод для получения исходного кода (заменён с GET /api/code/{algoId}/source)
        public async Task<string?> GetAlgorithmSourceAsync(int algoId)
        {
            try
            {
                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                if (!System.IO.File.Exists(codeFilePath))
                {
                    _logger.LogWarning($"Source file not found for algoId {algoId}: {codeFilePath}");
                    return null;
                }
                var source = await System.IO.File.ReadAllTextAsync(codeFilePath);
                _logger.LogInformation($"Fetched source for algoId {algoId}, length: {source.Length}");
                return source;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting source for algoId {AlgoId}", algoId);
                return null;
            }
        }

        // получение списка алгоритмов (ID и Имя) (заменён с GET /api/code/algorithms)
        public async Task<List<AlgorithmListItemClientDto>?> GetAlgorithmsListAsync()
        {
            try
            {
                var algorithms = await _context.Algorithms
                    .OrderBy(a => a.AlgoName)
                    .Select(a => new AlgorithmListItemClientDto
                    {
                        AlgoId = a.AlgoId,
                        AlgorithmName = a.AlgoName
                    })
                    .ToListAsync();
                
                _logger.LogInformation($"Fetched {algorithms.Count} algorithms");
                return algorithms;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting algorithms list");
                return null;
            }
        }

        public async Task<AlgorithmPseudoCodeDto?> GetAlgorithmPseudoCodeAsync(int algoId)
        {
            try
            {
                var algo = await _context.Algorithms.FindAsync(algoId);
                if (algo == null) return null;

                // Загружаем шаги
                var steps = await _context.AlgorithmSteps
                    .Where(s => s.AlgoId == algoId)
                    .OrderBy(s => s.AlgoStep)
                    .ToListAsync();

                // Загружаем все переменные одним запросом
                var allVariables = await _context.TrackedVariables
                    .Where(tv => tv.AlgoId == algoId)
                    .ToListAsync();

                // Формируем DTO вручную
                var resultSteps = new List<PseudoCodeStepDto>();
                foreach (var step in steps)
                {
                    var stepVars = allVariables
                        .Where(tv => tv.AlgoStep == step.AlgoStep)
                        .ToList();

                    resultSteps.Add(new PseudoCodeStepDto
                    {
                        StepNumber = step.AlgoStep,
                        PseudoCodeLine = step.PseudoCodeLine,
                        Description = step.StepDescription,
                        DisplayStepNumber = step.DisplayStepNumber,
                        Variables = stepVars.Select(tv => tv.VarName).ToList(),
                        VarTypes = stepVars.ToDictionary(tv => tv.VarName, tv => tv.VarType)
                    });
                }

                return new AlgorithmPseudoCodeDto
                {
                    AlgoId = algoId,
                    PseudoCode = algo.PseudoCode,
                    Steps = resultSteps
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting pseudo code for algoId {AlgoId}", algoId);
                return null;
            }
        }

        public class AlgorithmPseudoCodeDto
        {
            public int AlgoId { get; set; }
            public string PseudoCode { get; set; } = string.Empty;
            public List<PseudoCodeStepDto> Steps { get; set; } = new();
        }

        public class PseudoCodeStepDto
        {
            public int StepNumber { get; set; }
            public int PseudoCodeLine { get; set; }
            public string Description { get; set; } = string.Empty;
            public string DisplayStepNumber { get; set; } = string.Empty;
            public List<string> Variables { get; set; } = new();
            public Dictionary<string, string> VarTypes { get; set; } = new();
        }



        public async Task<ClientAlgorithmEditorBundleDto?> GetAlgorithmEditorBundleAsync(int algoId)
        {
            try
            {
                var algorithm = await _context.Algorithms
                    .Include(a => a.AlgorithmSteps)
                    .FirstOrDefaultAsync(a => a.AlgoId == algoId);
                
                if (algorithm == null)
                {
                    _logger.LogWarning($"Algorithm not found for editor bundle: {algoId}");
                    return null;
                }

                // Читаем исходный код из файла
                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                var codeContent = System.IO.File.Exists(codeFilePath)
                    ? await System.IO.File.ReadAllTextAsync(codeFilePath)
                    : string.Empty;

                // Формируем шаги из БД
                var configuredSteps = await _context.AlgorithmSteps
                    .Where(a => a.AlgoId == algoId)
                    .OrderBy(a => a.AlgoStep)
                    .Include(a => a.TrackedVariables)
                    .ToListAsync();

                var allConfiguredSteps = new List<ClientAlgorithmStepDetailDto>();
                foreach (var step in configuredSteps)
                {
                    var trackedVars = await _context.TrackedVariables
                        .Where(tv => tv.AlgoId == algoId && tv.AlgoStep == step.AlgoStep)
                        .OrderBy(tv => tv.Sequence)
                        .ToListAsync();

                    allConfiguredSteps.Add(new ClientAlgorithmStepDetailDto
                    {
                        StepNumber = step.AlgoStep,
                        Description = step.StepDescription,
                        LineNumber = trackedVars.Any() ? trackedVars.First().LineNumber : 0,
                        Variables = trackedVars.Select(tv => tv.VarName).ToList(),
                        VarType = trackedVars.Any() ? trackedVars.First().VarType : null,
                        Difficult = step.Difficult
                    });
                }

                var result = new ClientAlgorithmEditorBundleDto
                {
                    AlgoId = algorithm.AlgoId,
                    AlgorithmName = algorithm.AlgoName,
                    PseudoCode = algorithm.PseudoCode,
                    CodeContent = codeContent,
                    AllConfiguredSteps = allConfiguredSteps
                };

                _logger.LogInformation($"Fetched editor bundle for algoId {algoId}, steps: {allConfiguredSteps.Count}");
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting editor bundle for algoId {AlgoId}", algoId);
                return null;
            }
        }


        public async Task<ClientCreateAlgorithmResponseDto?> CreateAlgorithmAsync(
            string name,
            string codeContent,
            string pseudoCode,
            List<InputValueSetupViewModel> clientInputSetups,
            List<PseudoCodeMappingViewModel> clientMappingSteps)
        {
            try
            {
                // Создаём алгоритм в БД
                var algorithm = new Data.Models.Algorithm
                {
                    AlgoName = name,
                    SrcPath = Path.Combine(StorageDirectory, $"{Guid.NewGuid()}.cs"),
                    PseudoCode = pseudoCode
                };

                _context.Algorithms.Add(algorithm);
                await _context.SaveChangesAsync();

                int algoId = algorithm.AlgoId;

                // Сохраняем файл кода
                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                await System.IO.File.WriteAllTextAsync(codeFilePath, codeContent);
                algorithm.SrcPath = codeFilePath;

                // Сохраняем шаги и переменные на основе маппинга
                // Входные переменные используют AlgoStep = 0
                foreach (var setup in clientInputSetups.Where(s => !string.IsNullOrWhiteSpace(s.VariableName)))
                {
                    var algoStep = new Data.Models.AlgorithmStep
                    {
                        AlgoId = algoId,
                        AlgoStep = 0, // Входные данные — шаг 0
                        StepDescription = setup.Description?.Replace("'", "''") ?? "",
                        DisplayStepNumber = "",
                        PseudoCodeLine = 0,
                        Difficult = 0.5f
                    };
                    _context.AlgorithmSteps.Add(algoStep);

                    var trackedVar = new Data.Models.TrackedVariable
                    {
                        AlgoId = algoId,
                        AlgoStep = 0,
                        Sequence = setup.LineNumberInCode,
                        LineNumber = setup.LineNumberInCode,
                        VarName = setup.VariableName!,
                        VarType = string.Empty
                    };
                    _context.TrackedVariables.Add(trackedVar);
                }

                // Шаги из маппинга псевдокода
                foreach (var step in clientMappingSteps)
                {
                    var algoStep = new Data.Models.AlgorithmStep
                    {
                        AlgoId = algoId,
                        AlgoStep = step.StepNumber,
                        StepDescription = step.Description,
                        DisplayStepNumber = $"Шаг {step.StepNumber}",
                        PseudoCodeLine = step.PseudoCodeLine,
                        Difficult = 0.5f
                    };
                    _context.AlgorithmSteps.Add(algoStep);

                    var variables = step.GetVariableList();
                    for (int i = 0; i < variables.Count; i++)
                    {
                        var trackedVar = new Data.Models.TrackedVariable
                        {
                            AlgoId = algoId,
                            AlgoStep = step.StepNumber,
                            Sequence = i + 1,
                            LineNumber = step.LineNumberInCode,
                            VarName = variables[i],
                            VarType = string.Empty
                        };
                        _context.TrackedVariables.Add(trackedVar);
                    }
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Created algorithm {algoId} with name '{name}'");
                return new ClientCreateAlgorithmResponseDto { AlgoId = algoId };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating algorithm {Name}", name);
                return null;
            }
        }

        public async Task<bool> UpdateAlgorithmAsync(
            int algoId,
            string name,
            string codeContent,
            string pseudoCode,
            List<InputValueSetupViewModel> clientInputSetups,
            List<PseudoCodeMappingViewModel> clientMappingSteps)
        {
            try
            {
                // Проверяем существование алгоритма (без отслеживания)
                var algorithmExists = await _context.Algorithms.AnyAsync(a => a.AlgoId == algoId);
                if (!algorithmExists)
                {
                    _logger.LogWarning($"Algorithm not found for update: {algoId}");
                    return false;
                }

                // Обновляем алгоритм
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE algorithms SET algo_name = {name}, src_path = '{Path.Combine(StorageDirectory, $"{algoId}.cs")}', pseudo_code = '{pseudoCode.Replace("'", "''")}' WHERE algo_id = {algoId}");

                // Сохраняем файл кода
                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                await System.IO.File.WriteAllTextAsync(codeFilePath, codeContent);



                // Удаляем старые шаги и переменные
                await _context.Database.ExecuteSqlRawAsync(
                    "DELETE FROM trackedvariables WHERE algo_id = @p0", new Npgsql.NpgsqlParameter("@p0", algoId));
                await _context.Database.ExecuteSqlRawAsync(
                    "DELETE FROM algorithmsteps WHERE algo_id = @p0", new Npgsql.NpgsqlParameter("@p0", algoId));

                // Сохраняем новые шаги через SQL
                // Входные переменные используют AlgoStep = 0
                foreach (var setup in clientInputSetups.Where(s => !string.IsNullOrWhiteSpace(s.VariableName)))
                {
                    var desc = setup.Description?.Replace("'", "''") ?? "";
                    var varName = setup.VariableName?.Replace("'", "''");
                    
                    // Вставка AlgorithmStep через SQL
                    await _context.Database.ExecuteSqlRawAsync(
                        "INSERT INTO algorithmsteps (algo_id, algo_step, step_description, display_step_number, pseudo_code_line, difficult) VALUES (@algoId, 0, @desc, '', 0, 0.5)",
                        new Npgsql.NpgsqlParameter("@algoId", algoId),
                        new Npgsql.NpgsqlParameter("@desc", desc));
                    
                    // Вставка TrackedVariable через SQL
                    await _context.Database.ExecuteSqlRawAsync(
                        "INSERT INTO trackedvariables (sequence, line_number, var_type, var_name, algo_step, algo_id) VALUES (@seq, @lineNum, '', @varName, 0, @algoId)",
                        new Npgsql.NpgsqlParameter("@seq", setup.LineNumberInCode),
                        new Npgsql.NpgsqlParameter("@lineNum", setup.LineNumberInCode),
                        new Npgsql.NpgsqlParameter("@varName", varName),
                        new Npgsql.NpgsqlParameter("@algoId", algoId));
                }

                // Шаги из маппинга - исключаем шаг 0 (он обрабатывается через clientInputSetups)
                // Группируем по StepNumber, объединяя переменные из дублирующихся шагов
                var stepsGrouped = clientMappingSteps
                    .Where(s => s.StepNumber > 0)
                    .GroupBy(s => s.StepNumber)
                    .Select(g => new PseudoCodeMappingViewModel
                    {
                        StepNumber = g.Key,
                        Description = g.First().Description,
                        LineNumberInCode = g.First().LineNumberInCode,
                        VariablesToTrackRaw = string.Join(",", g.SelectMany(s => s.GetVariableList()).Distinct())
                    })
                    .ToList();

                foreach (var step in stepsGrouped)
                {
                    var vars = step.GetVariableList();

                    var stepDesc = step.Description?.Replace("'", "''") ?? "";

                    // Вставка AlgorithmStep через SQL
                    await _context.Database.ExecuteSqlRawAsync(
                        "INSERT INTO algorithmsteps (algo_id, algo_step, step_description, display_step_number, pseudo_code_line, difficult) VALUES (@algoId, @stepNum, @stepDesc, '', @stepNum, 0.5)",
                        new Npgsql.NpgsqlParameter("@algoId", algoId),
                        new Npgsql.NpgsqlParameter("@stepNum", step.StepNumber),
                        new Npgsql.NpgsqlParameter("@stepDesc", stepDesc));

                    // Убираем дубликаты переменных на одном шаге (уникальный индекс: algo_id + algo_step + var_name)
                    var uniqueVariables = step.GetVariableList().Distinct().Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
                    for (int i = 0; i < uniqueVariables.Count; i++)
                    {
                        var varName = uniqueVariables[i]?.Replace("'", "''");
                        // Вставка TrackedVariable через SQL
                        await _context.Database.ExecuteSqlRawAsync(
                            "INSERT INTO trackedvariables (sequence, line_number, var_type, var_name, algo_step, algo_id) VALUES (@seq, @lineNum, '', @varName, @stepNum, @algoId)",
                            new Npgsql.NpgsqlParameter("@seq", i + 1),
                            new Npgsql.NpgsqlParameter("@lineNum", step.LineNumberInCode),
                            new Npgsql.NpgsqlParameter("@varName", varName),
                            new Npgsql.NpgsqlParameter("@stepNum", step.StepNumber),
                            new Npgsql.NpgsqlParameter("@algoId", algoId));
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating algorithm {AlgoId}", algoId);
                return false;
            }
        }

        // Удаление алгоритма (из TaskManagementEditorPage) (заменён с DELETE /api/code/{id})
        public async Task<bool> DeleteAlgorithmAsync(int algoId)
        {
            try
            {
                var algorithm = await _context.Algorithms.FindAsync(algoId);
                if (algorithm == null)
                {
                    _logger.LogWarning($"Algorithm not found for deletion: {algoId}");
                    return false;
                }

                // Удаляем связанные данные
                var steps = _context.AlgorithmSteps.Where(a => a.AlgoId == algoId);
                var vars = _context.TrackedVariables.Where(tv => tv.AlgoId == algoId);
                var tests = _context.Tests.Where(t => t.AlgoId == algoId);

                _context.TrackedVariables.RemoveRange(vars);
                _context.AlgorithmSteps.RemoveRange(steps);
                _context.Tests.RemoveRange(tests);
                _context.Algorithms.Remove(algorithm);

                await _context.SaveChangesAsync();

                // Удаляем файлы
                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                if (System.IO.File.Exists(codeFilePath))
                    System.IO.File.Delete(codeFilePath);

                if (!string.IsNullOrEmpty(algorithm.PseudoCode) && System.IO.File.Exists(algorithm.PseudoCode))
                    System.IO.File.Delete(algorithm.PseudoCode);

                _logger.LogInformation($"Deleted algorithm {algoId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting algorithm {AlgoId}", algoId);
                return false;
            }
        }

        public async Task<ClientAlgorithmModelDto?> GetAlgorithmInfoAsync(int algoId)
        {
            try
            {
                var algorithm = await _context.Algorithms.FindAsync(algoId);
                if (algorithm == null)
                {
                    _logger.LogWarning($"Algorithm not found for info: {algoId}");
                    return null;
                }

                var result = new ClientAlgorithmModelDto
                {
                    AlgoId = algorithm.AlgoId,
                    AlgoPath = algorithm.SrcPath,
                    PseudoCode = algorithm.PseudoCode,
                    AlgorithmName = algorithm.AlgoName
                };

                _logger.LogInformation($"Fetched info for algorithm {algoId}: {algorithm.AlgoName}");
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting algorithm info for {AlgoId}", algoId);
                return null;
            }
        }

        public async Task<List<ClientApiAlgoStepDto>?> GetApiAlgorithmStepsAsync(int algoId)
        {
            try
            {
                var steps = await _context.AlgorithmSteps
                    .Where(a => a.AlgoId == algoId)
                    .OrderBy(a => a.AlgoStep)
                    .Select(a => new ClientApiAlgoStepDto
                    {
                        Step = a.AlgoStep,
                        Description = a.StepDescription,
                        Difficult = a.Difficult
                    })
                    .ToListAsync();

                _logger.LogInformation($"Fetched {steps.Count} steps for algoId {algoId}");
                return steps;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting API steps for algoId {AlgoId}", algoId);
                return null;
            }
        }

        public async Task<List<ClientApiTrackVariableDto>?> GetApiTrackedVariablesAsync(int algoId)
        {
            try
            {
                var variables = await _context.TrackedVariables
                    .Where(tv => tv.AlgoId == algoId)
                    .OrderBy(tv => tv.Sequence)
                    .Select(tv => new ClientApiTrackVariableDto
                    {
                        Sequence = (int)(tv.Sequence ?? 0),
                        LineNumber = tv.LineNumber,
                        VarName = tv.VarName,
                        VarType = tv.VarType,
                        Step = tv.AlgoStep
                    })
                    .ToListAsync();

                _logger.LogInformation($"Fetched {variables.Count} tracked variables for algoId {algoId}");
                return variables;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting API variables for algoId {AlgoId}", algoId);
                return null;
            }
        }

        // Метод для проверки выполнения кода (заменён с POST /api/code/execute-temporary)
        public async Task<ClientCodeExecutionResponseDto?> ExecuteTemporaryCodeAsync(string codeContent, string language = "cs", int timeout = 20)
        {
            if (string.IsNullOrWhiteSpace(codeContent))
            {
                return new ClientCodeExecutionResponseDto { IsSuccessful = false, Error = "Код для выполнения пуст." };
            }

            try
            {
                // Создаем директорию если не существует
                if (!System.IO.Directory.Exists(StorageDirectory))
                    System.IO.Directory.CreateDirectory(StorageDirectory);

                // Сохраняем временный файл
                var tempFileName = $"temp_{Guid.NewGuid()}.cs";
                var tempFilePath = Path.Combine(StorageDirectory, tempFileName);
                await System.IO.File.WriteAllTextAsync(tempFilePath, codeContent);

                // Выполняем код через InterpreterService
                var codeModel = await _interpreterService.ExecuteCodeAsync(tempFilePath);

                // Удаляем временный файл
                try
                {
                    System.IO.File.Delete(tempFilePath);
                    System.IO.File.Delete(Path.Combine(StorageDirectory, $"{tempFileName}output.txt"));
                    System.IO.File.Delete(Path.Combine(StorageDirectory, $"{tempFileName}errors.txt"));
                    System.IO.File.Delete(Path.Combine(StorageDirectory, $"{tempFileName}warnings.txt"));
                }
                catch { /* Игнорируем ошибки удаления временных файлов */ }

                // Маппинг CodeModel → ClientCodeExecutionResponseDto
                return new ClientCodeExecutionResponseDto
                {
                    Output = codeModel.StandardOutput,
                    Error = codeModel.ErrorOutput,
                    Warning = codeModel.WarningOutput,
                    ExecutionTime = 0, // Время выполнения нужно считать отдельно
                    IsSuccessful = codeModel.IsSuccessful
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in temporary code execution");
                return new ClientCodeExecutionResponseDto { IsSuccessful = false, Error = $"Критическая ошибка при выполнении: {ex.Message}" };
            }
        }

        public async Task<List<TestDto>?> GetTestsListAsync()
        {
            try
            {
                var tests = await _context.Tests
                    .OrderBy(t => t.TestId)
                    .Select(t => new TestDto
                    {
                        TestId = t.TestId,
                        AlgoId = t.AlgoId,
                        Description = t.Description,
                        TestName = t.TestName,
                        Difficult = t.Difficult,
                        SolvedCount = t.SolvedCount,
                        UnsolvedCount = t.UnsolvedCount
                    })
                    .ToListAsync();

                _logger.LogInformation($"Fetched {tests.Count} tests");
                return tests;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting tests list");
                return null;
            }
        }

        public async Task<bool> DeleteTestAsync(int testId)
        {
            try
            {
                var test = await _context.Tests.FindAsync(testId);
                if (test == null)
                {
                    _logger.LogWarning($"Test not found for deletion: {testId}");
                    return false;
                }

                // Удаляем связанные данные
                var inputData = _context.TestInputData.Where(t => t.TestId == testId);
                var stepResponses = _context.TestStepResponses.Where(t => t.TestId == testId);
                
                _context.TestInputData.RemoveRange(inputData);
                _context.TestStepResponses.RemoveRange(stepResponses);
                _context.Tests.Remove(test);

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Deleted test {testId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting test {TestId}", testId);
                return false;
            }
        }

        public async Task<TestDetailsDto?> GetTestDetailsAsync(int testId)
        {
            try
            {
                // Загружаем тест с связанными данными
                var test = await _context.Tests
                    .Include(t => t.Algo)
                    .FirstOrDefaultAsync(t => t.TestId == testId);

                if (test == null)
                {
                    _logger.LogWarning($"Test not found for details: {testId}");
                    return null;
                }

                // Загружаем входные данные теста
                var inputData = await _context.TestInputData
                    .Where(t => t.TestId == testId)
                    .ToListAsync();

                // Загружаем шаги алгоритма
                var algoSteps = await _context.AlgorithmSteps
                    .Where(a => a.AlgoId == test.AlgoId)
                    .OrderBy(a => a.AlgoStep)
                    .ToListAsync();

                var result = new TestDetailsDto
                {
                    Test = new TestDto
                    {
                        TestId = test.TestId,
                        AlgoId = test.AlgoId,
                        Description = test.Description,
                        TestName = test.TestName,
                        Difficult = test.Difficult,
                        SolvedCount = test.SolvedCount,
                        UnsolvedCount = test.UnsolvedCount
                    },
                    Algorithm = new ClientAlgorithmModelDto
                    {
                        AlgoId = test.Algo.AlgoId,
                        AlgoPath = test.Algo.SrcPath,
                        PseudoCode = test.Algo.PseudoCode,
                        AlgorithmName = test.Algo.AlgoName
                    },
                    InputTestData = inputData.Select(t => new InputTestDataDto
                    {
                        TestId = t.TestId,
                        VarName = t.VarName,
                        VarValue = t.VarValue,
                        VarType = t.VarType,
                        LineNumber = t.LineNumber
                    }).ToList(),
                    AlgoSteps = algoSteps.Select(a => new ClientApiAlgoStepDto
                    {
                        Step = a.AlgoStep,
                        Description = a.StepDescription,
                        Difficult = a.Difficult
                    }).ToList()
                };

                _logger.LogInformation($"Fetched details for test {testId}: {test.TestName}");
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting test details for {TestId}", testId);
                return null;
            }
        }

        public async Task<TestDto?> CreateTestAsync(TestDto test, List<InputTestDataDto> inputData)
        {
            try
            {
                // Создаём тест в БД
                var testEntity = new Data.Models.Test
                {
                    AlgoId = test.AlgoId,
                    Description = test.Description ?? "",
                    TestName = test.TestName ?? "",
                    Difficult = test.Difficult,
                    SolvedCount = test.SolvedCount,
                    UnsolvedCount = test.UnsolvedCount
                };

                _context.Tests.Add(testEntity);
                await _context.SaveChangesAsync();

                int testId = testEntity.TestId;

                // Сохраняем входные данные
                if (inputData != null && inputData.Any())
                {
                    foreach (var input in inputData)
                    {
                        var testData = new Data.Models.TestInputData
                        {
                            TestId = testId,
                            VarName = input.VarName ?? "",
                            VarValue = input.VarValue ?? "",
                            VarType = input.VarType ?? "",
                            LineNumber = input.LineNumber
                        };
                        _context.TestInputData.Add(testData);
                    }
                    await _context.SaveChangesAsync();
                }

                // Вычисляем и сохраняем эталонные значения
                try
                {
                    await _referenceValueService.ComputeAndSaveReferenceValuesAsync(test.AlgoId, testId);
                    _logger.LogInformation("Эталонные значения вычислены и сохранены для testId={TestId}", testId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка вычисления эталонных значений для testId={TestId}", testId);
                    // Не останавливаем создание теста, но логируем ошибку
                }

                _logger.LogInformation($"Created test {testId} for algoId {test.AlgoId}");
                return new TestDto
                {
                    TestId = testId,
                    AlgoId = test.AlgoId,
                    Description = test.Description,
                    TestName = test.TestName,
                    Difficult = test.Difficult,
                    SolvedCount = test.SolvedCount,
                    UnsolvedCount = test.UnsolvedCount
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating test for algoId {AlgoId}", test?.AlgoId);
                return null;
            }
        }

        public async Task<bool> UpdateTestAsync(int testId, TestDto test, List<InputTestDataDto> inputData)
        {
            try
            {
                var testEntity = await _context.Tests.FindAsync(testId);
                if (testEntity == null)
                {
                    _logger.LogWarning($"Test not found for update: {testId}");
                    return false;
                }

                // Обновляем данные теста
                testEntity.AlgoId = test.AlgoId;
                testEntity.Description = test.Description ?? "";
                testEntity.TestName = test.TestName ?? "";
                testEntity.Difficult = test.Difficult;
                testEntity.SolvedCount = test.SolvedCount;
                testEntity.UnsolvedCount = test.UnsolvedCount;

                // Удаляем старые входные данные
                var existingInput = _context.TestInputData.Where(t => t.TestId == testId);
                _context.TestInputData.RemoveRange(existingInput);

                // Сохраняем новые входные данные
                if (inputData != null && inputData.Any())
                {
                    foreach (var input in inputData)
                    {
                        var testData = new Data.Models.TestInputData
                        {
                            TestId = testId,
                            VarName = input.VarName ?? "",
                            VarValue = input.VarValue ?? "",
                            VarType = input.VarType ?? "",
                            LineNumber = input.LineNumber
                        };
                        _context.TestInputData.Add(testData);
                    }
                }

                await _context.SaveChangesAsync();

                // Пересчитываем эталонные значения, так как входные данные могли измениться
                try
                {
                    await _referenceValueService.ComputeAndSaveReferenceValuesAsync(test.AlgoId, testId);
                    _logger.LogInformation("Эталонные значения пересчитаны для testId={TestId}", testId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка пересчёта эталонных значений для testId={TestId}", testId);
                    // Не останавливаем обновление теста, но логируем ошибку
                }

                _logger.LogInformation($"Updated test {testId}");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating test {TestId}", testId);
                return false;
            }
        }

        public async Task<int?> CreateTestWithValuesAsync(int algoId, List<VariableUpdateDto> updates)
        {
            try
            {
                // Проверка входных данных
                if (updates == null || !updates.Any())
                {
                    _logger.LogWarning("Empty updates list for CreateTestWithValuesAsync");
                    return null;
                }

                // Проверка уникальности VariableName
                var duplicateVarNames = updates.GroupBy(u => u.VariableName)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key);
                if (duplicateVarNames.Any())
                {
                    _logger.LogWarning($"Duplicate variable names: {string.Join(", ", duplicateVarNames)}");
                    return null;
                }

                // Проверка существования алгоритма
                var algorithm = await _context.Algorithms.FindAsync(algoId);
                if (algorithm == null)
                {
                    _logger.LogWarning($"Algorithm not found for CreateTestWithValuesAsync: {algoId}");
                    return null;
                }

                var codeFilePath = Path.Combine(StorageDirectory, $"{algoId}.cs");
                if (!System.IO.File.Exists(codeFilePath))
                {
                    _logger.LogWarning($"Code file not found: {codeFilePath}");
                    return null;
                }

                var codeLines = await System.IO.File.ReadAllLinesAsync(codeFilePath);
                var typeMap = new Dictionary<string, (string Type, int Rank, int Line, int LineCount)>();

                // Определяем типы переменных
                for (int i = 0; i < codeLines.Length; i++)
                {
                    var line = codeLines[i].Trim();
                    if (line.Contains("=") && !line.StartsWith("//"))
                    {
                        var parts = line.Split('=', StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length > 0)
                        {
                            var decl = parts[0].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            if (decl.Length >= 2)
                            {
                                var type = decl[0];
                                var name = decl[1].TrimEnd(';');
                                int rank = type.EndsWith("[]") ? 1 : type.EndsWith("[,]") ? 2 : 0;
                                type = type.Replace("[]", string.Empty).Replace("[,]", string.Empty);
                                int lineCount = 1;

                                if (rank > 0)
                                {
                                    int j = i;
                                    int braceCount = codeLines[i].Count(c => c == '{') - codeLines[i].Count(c => c == '}');
                                    bool foundSemicolon = codeLines[i].Trim().EndsWith(";");
                                    while (j < codeLines.Length && (!foundSemicolon || braceCount > 0))
                                    {
                                        j++;
                                        if (j < codeLines.Length)
                                        {
                                            braceCount += codeLines[j].Count(c => c == '{') - codeLines[j].Count(c => c == '}');
                                            foundSemicolon |= codeLines[j].Trim().EndsWith(";");
                                        }
                                    }
                                    lineCount = j - i + (foundSemicolon ? 1 : 0);
                                }

                                typeMap[name] = (type, rank, i + 1, lineCount);
                            }
                        }
                    }
                }

                // Копируем строки для модификации
                var newLines = codeLines.ToList();
                foreach (var updateGroup in updates.GroupBy(u => u.LineNumber))
                {
                    int lineNumber = updateGroup.Key;
                    if (lineNumber > codeLines.Length)
                    {
                        _logger.LogWarning($"Line {lineNumber} out of bounds");
                        return null;
                    }

                    foreach (var update in updateGroup)
                    {
                        if (!typeMap.TryGetValue(update.VariableName, out var typeInfo))
                        {
                            _logger.LogWarning($"Variable {update.VariableName} not found in code");
                            return null;
                        }

                        if (typeInfo.Line != lineNumber)
                        {
                            _logger.LogWarning($"Variable {update.VariableName} not initialized at line {lineNumber}");
                            return null;
                        }

                        string newValue;
                        if (typeInfo.Rank == 0)
                        {
                            if (typeInfo.Type == "string")
                                newValue = $"\"{update.Value}\"";
                            else if (typeInfo.Type == "char")
                                newValue = $"'{update.Value}'";
                            else
                                newValue = update.Value;
                        }
                        else if (typeInfo.Rank == 1)
                        {
                            newValue = $"{{ {update.Value} }}";
                        }
                        else
                        {
                            var rows = updateGroup.Where(u => u.VariableName == update.VariableName)
                                .Select(u => u.Value).ToList();
                            newValue = $"{{ {{ {string.Join("}, {", rows)} }} }}";
                        }

                        var originalLine = codeLines[typeInfo.Line - 1];
                        var assignIndex = originalLine.IndexOf('=');
                        if (assignIndex < 0)
                        {
                            _logger.LogWarning($"Assignment operator not found for {update.VariableName}");
                            return null;
                        }

                        newLines[typeInfo.Line - 1] = originalLine.Substring(0, assignIndex + 1) + $" {newValue};";

                        for (int i = 1; i < typeInfo.LineCount; i++)
                        {
                            if (typeInfo.Line - 1 + i < newLines.Count)
                                newLines[typeInfo.Line - 1 + i] = "";
                        }
                    }
                }

                while (newLines.Count < codeLines.Length)
                    newLines.Add("");

                // Начинаем транзакцию с использованием execution strategy для Npgsql
                var executionStrategy = _context.Database.CreateExecutionStrategy();
                int? testId = await executionStrategy.ExecuteAsync<int?>(async () =>
                {
                    await using var transaction = await _context.Database.BeginTransactionAsync();

                    try
                    {
                        // Сохраняем временный тестовый файл для проверки
                        var tryExecuteFilePath = Path.Combine(StorageDirectory, $"test{algoId}_-1.cs");
                        await System.IO.File.WriteAllTextAsync(tryExecuteFilePath, string.Join("\n", newLines));

                        var codeModel = await _interpreterService.ExecuteCodeAsync(tryExecuteFilePath);

                        var filesToDelete = new List<string>
                        {
                            Path.Combine(StorageDirectory, $"test{algoId}_-1.cs"),
                            Path.Combine(StorageDirectory, $"test{algoId}_-1output.txt"),
                            Path.Combine(StorageDirectory, $"test{algoId}_-1errors.txt"),
                            Path.Combine(StorageDirectory, $"test{algoId}_-1warnings.txt"),
                        };

                        if (!codeModel.IsSuccessful)
                        {
                            foreach (var file in filesToDelete)
                                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
                            
                            _logger.LogWarning($"Test execution failed: {codeModel.ErrorOutput}");
                            await transaction.RollbackAsync();
                            return null;
                        }

                        // Создаём запись в таблице tests
                        var test = new Data.Models.Test
                        {
                            AlgoId = algoId,
                            Description = "",
                            TestName = "",
                            Difficult = 0.5f,
                            SolvedCount = 0,
                            UnsolvedCount = 0
                        };

                        _context.Tests.Add(test);
                        await _context.SaveChangesAsync();

                        int testId = test.TestId;

                    // Создаём записи в таблице testinputdata
                    foreach (var update in updates)
                    {
                        if (!typeMap.TryGetValue(update.VariableName, out var typeInfo))
                            continue;
                        string type = typeInfo.Type + string.Concat(Enumerable.Repeat("[]", typeInfo.Rank));
                        var testData = new Data.Models.TestInputData
                        {
                            TestId = testId,
                            VarName = update.VariableName,
                            VarValue = update.Value,
                            VarType = type,
                            LineNumber = update.LineNumber
                        };
                        _context.TestInputData.Add(testData);
                    }

                        await _context.SaveChangesAsync();

                        // Сохраняем тестовый файл
                        var testFilePath = Path.Combine(StorageDirectory, $"test{algoId}_{testId}.cs");
                        await System.IO.File.WriteAllTextAsync(testFilePath, string.Join("\n", newLines));

                        // Фиксируем транзакцию
                        await transaction.CommitAsync();

                        // Удаляем временные файлы
                        foreach (var file in filesToDelete)
                            if (System.IO.File.Exists(file)) System.IO.File.Delete(file);

                        _logger.LogInformation($"Created test {testId} for algoId {algoId}");

                        // Вычисляем и сохраняем эталонные значения
                        try
                        {
                            await _referenceValueService.ComputeAndSaveReferenceValuesAsync(algoId, testId);
                            _logger.LogInformation("Эталонные значения вычислены и сохранены для testId={TestId}", testId);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Ошибка вычисления эталонных значений для testId={TestId}", testId);
                            // Не останавливаем создание теста, но логируем ошибку
                        }

                        return (int?)testId;
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                });
                
                return testId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in CreateTestWithValuesAsync for algoId {AlgoId}", algoId);
                return null;
            }
        }

        public async Task<bool> CreateHelperAsync(int testId, TestDto test)
        {
            try
            {
                var testEntity = await _context.Tests.FindAsync(testId);
                if (testEntity == null)
                {
                    _logger.LogWarning($"Test not found for CreateHelperAsync: {testId}");
                    return false;
                }

                // Обновляем данные теста
                testEntity.AlgoId = test.AlgoId;
                testEntity.Description = test.Description ?? "";
                testEntity.TestName = test.TestName ?? "";
                testEntity.Difficult = test.Difficult;
                testEntity.SolvedCount = test.SolvedCount;
                testEntity.UnsolvedCount = test.UnsolvedCount;

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Updated test {testId} via CreateHelperAsync");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in CreateHelperAsync for testId {TestId}", testId);
                return false;
            }
        }

        public async Task<bool> ModifyTestAsync(int codeId, int testId)
        {
            try
            {
                // Формируем пути к файлам
                var sourceFilePath = Path.Combine(StorageDirectory, $"test{codeId}_{testId}.cs");
                var modifiedFilePath = Path.Combine(StorageDirectory, $"test{codeId}_{testId}modified.cs");

                // Проверяем существование исходного файла
                if (!System.IO.File.Exists(sourceFilePath))
                {
                    var error = $"Source file not found: {sourceFilePath}";
                    _logger.LogError(error);
                    return false;
                }

                // Удаляем старый модифицированный файл для перезаписи
                if (System.IO.File.Exists(modifiedFilePath))
                {
                    System.IO.File.Delete(modifiedFilePath);
                    _logger.LogInformation($"Deleted old modified file: {modifiedFilePath}");
                }

                // Читаем исходный код
                var sourceLines = await System.IO.File.ReadAllLinesAsync(sourceFilePath);
                _logger.LogInformation($"Read source file: {sourceFilePath}, lines: {sourceLines.Length}");

                // Читаем входные данные из БД для подстановки значений
                var inputData = await _context.TestInputData
                    .Where(t => t.TestId == testId)
                    .ToListAsync();

                var inputValues = inputData.ToDictionary(
                    i => i.VarName,
                    i => (Value: i.VarValue, Type: i.VarType, LineNumber: i.LineNumber));

                _logger.LogInformation($"Read {inputValues.Count} input values for testId={testId}");

                // Читаем трекеры из TrackedVariables (Step > 0, т.е. не входные данные)
                var trackers = await _context.TrackedVariables
                    .Where(t => t.AlgoId == codeId && t.AlgoStep > 0)
                    .GroupBy(t => t.LineNumber)
                    .Select(g => new
                    {
                        LineNumber = g.Key,
                        Variables = g.Select(v => v.VarName).ToArray()
                    })
                    .ToListAsync();

                var trackerList = trackers.Select(t => (t.LineNumber, t.Variables)).ToList();
                if (!trackerList.Any())
                {
                    var error = $"No trackers found for algoId={codeId} with Step > 0";
                    _logger.LogWarning(error);
                    return false;
                }
                _logger.LogInformation($"Read {trackerList.Count} tracker groups from TrackedVariables");

                // Сортируем трекеры по номеру строки
                trackerList.Sort((a, b) => a.LineNumber.CompareTo(b.LineNumber));

                // Собираем необходимые using директивы
        var requiredUsings = new HashSet<string>
        {
            "using System;",
            "using System.IO;",
            "using System.Collections.Generic;",
            "using System.Linq;"
        };
                var existingUsings = sourceLines
                    .TakeWhile(line => line.Trim().StartsWith("using "))
                    .Select(line => line.Trim())
                    .ToHashSet();
                var newUsings = requiredUsings.Except(existingUsings).ToList();

        // Находим начало тела метода Main
        int mainBodyStartLine = -1;
        bool foundMainSignature = false;
        for (int i = 0; i < sourceLines.Length; i++)
        {
            string line = sourceLines[i].Trim();
            if (!foundMainSignature && line.Contains("static void Main"))
            {
                foundMainSignature = true;
            }
            if (foundMainSignature && line.Contains("{"))
            {
                mainBodyStartLine = i + 1;
                break;
            }
        }

        if (mainBodyStartLine == -1)
        {
            var error = "Could not find Main method body.";
            _logger.LogError(error);
            return false;
        }

        _logger.LogInformation($"Found Main body start at line: {mainBodyStartLine}");

        // Парсим объявления переменных для определения типов
        var variableTypes = ParseVariableTypes(sourceLines);
        _logger.LogInformation($"Parsed variable types: {string.Join(", ", variableTypes.Keys)}");

        // Создаём новый список строк
        var modifiedLines = new List<string>();
        bool[] trackerInserted = new bool[trackerList.Count];

        // Добавляем новые using директивы
        modifiedLines.AddRange(newUsings);
        if (newUsings.Any() && existingUsings.Any())
            modifiedLines.Add("");
        modifiedLines.AddRange(sourceLines.TakeWhile(line => line.Trim().StartsWith("using ")));
        
        int stepCounter = 0;

        // Обрабатываем строки исходного кода
        for (int currentLine = 0; currentLine < sourceLines.Length; currentLine++)
        {
            // Пропускаем уже добавленные using
            if (sourceLines[currentLine].Trim().StartsWith("using "))
                continue;

            // Вставляем Initialize после начала тела Main
            if (currentLine == mainBodyStartLine - 1)
            {
                modifiedLines.Add(sourceLines[currentLine]); // Добавляем строку с {
                var userDataPath = Path.Combine(StorageDirectory, $"{codeId}_{testId}_userdata.txt");
                var escapedPath = userDataPath.Replace("\\", "\\\\");
                modifiedLines.Add($"    TestVariableTracker.Initialize(\"{codeId}_{testId}\", @\"{escapedPath}\");");
                continue;
            }

            // Добавляем текущую строку
            modifiedLines.Add(sourceLines[currentLine]);

            // Проверяем, нужно ли вставить трекер после текущей строки
            for (int i = 0; i < trackerList.Count; i++)
            {
                if (trackerInserted[i]) continue;

                var (lineNumber, variables) = trackerList[i];
                int sourceLineNumber = currentLine + 1; // Номер строки в исходном файле (1-based)
                if (sourceLineNumber == lineNumber)
                {
                    // Проверяем, является ли следующая строка открывающей скобкой {
                    bool nextLineIsBrace = (currentLine + 1 < sourceLines.Length) &&
                                           sourceLines[currentLine + 1].Trim() == "{";

                    if (nextLineIsBrace)
                    {
                        // Вставляем трекер ПОСЛЕ открывающей скобки, а не ДО неё
                        // Сначала добавим текущую строку (заголовок for/while/if)
                        // Потом в следующем шаге добавим { и трекер
                        continue;
                    }

                    stepCounter++;
                    string trackerVar = $"updates_{lineNumber}_{i}";
                    string trackerCall = $"    var {trackerVar} = TestVariableTracker.TrackVariables({lineNumber}, {stepCounter}, {string.Join(", ", variables.Select(v => $"(\"{v}\", {v})"))});";
                    modifiedLines.Add(trackerCall);
                    foreach (string variable in variables)
                    {
                        string typeCast = DetermineTypeCast(variable, variableTypes);
                        modifiedLines.Add($"    if ({trackerVar}.ContainsKey(\"{variable}\")) {variable} = {typeCast}{trackerVar}[\"{variable}\"];");
                    }
                    trackerInserted[i] = true;
                    _logger.LogInformation($"Inserted tracker for line {lineNumber}, variables: {string.Join(", ", variables)}");
                }
            }
        }

        // Второй проход: вставляем трекеры после открывающих скобок
        var finalLines = new List<string>();
        for (int i = 0; i < modifiedLines.Count; i++)
        {
            finalLines.Add(modifiedLines[i]);

            // Если текущая строка — это открывающая скобка {
            // и трекер относится к предыдущей строке (заголовку цикла)
            if (modifiedLines[i].Trim() == "{")
            {
                // Ищем трекер, который должен быть после предыдущей строки
                // Это трекеры, которые были пропущены в первом проходе
                for (int t = 0; t < trackerList.Count; t++)
                {
                    if (trackerInserted[t]) continue;

                    var (lineNumber, variables) = trackerList[t];
                    // Проверяем, была ли предыдущая строка заголовком этого трекера
                    // Сравниваем с sourceLines
                    int prevSourceLine = modifiedLines.Count > 0 ? i - 1 : -1;
                    // Простая проверка: если предыдущая строка содержит for/while/if
                    var prevLine = (i > 0) ? modifiedLines[i - 1].Trim() : "";
                    if (prevLine.Contains("for ") || prevLine.Contains("while ") || prevLine.Contains("if "))
                    {
                        stepCounter++;
                        string trackerVar = $"updates_{lineNumber}_{t}";
                        string trackerCall = $"    var {trackerVar} = TestVariableTracker.TrackVariables({lineNumber}, {stepCounter}, {string.Join(", ", variables.Select(v => $"(\"{v}\", {v})"))});";
                        finalLines.Add(trackerCall);
                        foreach (string variable in variables)
                        {
                            string typeCast = DetermineTypeCast(variable, variableTypes);
                            finalLines.Add($"    if ({trackerVar}.ContainsKey(\"{variable}\")) {variable} = {typeCast}{trackerVar}[\"{variable}\"];");
                        }
                        trackerInserted[t] = true;
                        _logger.LogInformation($"Inserted tracker after brace for line {lineNumber}, variables: {string.Join(", ", variables)}");
                        break;
                    }
                }
            }
        }
        modifiedLines = finalLines;

        // Добавляем класс TestVariableTracker
        modifiedLines.Add("");
        modifiedLines.Add(TestVariableTracker.GetTrackerMethodCode($"{codeId}_{testId}"));
        _logger.LogInformation($"Added TestVariableTracker class code");

        // Подставляем новые значения входных переменных из БД
        if (inputValues.Any())
        {
            modifiedLines = SubstituteInputValues(modifiedLines, inputValues, variableTypes);
            _logger.LogInformation($"Substituted {inputValues.Count} input values in modified file");
        }

        // Записываем в модифицированный файл
        await System.IO.File.WriteAllLinesAsync(modifiedFilePath, modifiedLines);
        _logger.LogInformation($"Created modified file: {modifiedFilePath}, lines: {modifiedLines.Count}");

        // Пересчитываем эталонные значения для модифицированного теста
        try
        {
            await _referenceValueService.ComputeAndSaveReferenceValuesAsync(codeId, testId);
            _logger.LogInformation("Эталонные значения пересчитаны для testId={TestId} после ModifyTestAsync", testId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка пересчёта эталонных значений после ModifyTestAsync для testId={TestId}", testId);
            // Не останавливаем выполнение, но логируем ошибку
        }

        return true;
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error in ModifyTestAsync for codeId {CodeId}, testId {TestId}", codeId, testId);
        return false;
    }
}

    private Dictionary<string, string> ParseVariableTypes(string[] codeLines)
{
    var typeMap = new Dictionary<string, string>();

    for (int i = 0; i < codeLines.Length; i++)
    {
        var line = codeLines[i].Trim();

        // Парсим объявления с присваиванием: int x = ...; int[] arr = ...;
        if (line.Contains("=") && !line.StartsWith("//") && !line.StartsWith("using ") && !line.Contains("static void Main"))
        {
            var parts = line.Split('=', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                var decl = parts[0].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (decl.Length >= 2)
                {
                    var type = decl[0];
                    var name = decl[1].TrimEnd(';');
                    typeMap[name] = type;
                }
            }
        }

        // Парсим объявления в for-циклах: for (int i = 0; ...) или for (int[] arr = ...)
        if (line.Contains("for "))
        {
            // Извлекаем часть между ( и ;
            var parenStart = line.IndexOf('(');
            var parenEnd = line.IndexOf(';', parenStart >= 0 ? parenStart : 0);
            if (parenStart >= 0 && parenEnd > parenStart)
            {
                var initPart = line.Substring(parenStart + 1, parenEnd - parenStart - 1).Trim();

                // Проверяем объявление переменной: int i или int[] arr
                var declMatch = System.Text.RegularExpressions.Regex.Match(initPart, @"^(?:var|(?:(?:int|float|double|bool|char|string|long|short|byte|uint|ulong|ushort|sbyte)(?:\[\])?))\s+(\w+)");
                if (declMatch.Success)
                {
                    var varName = declMatch.Groups[1].Value;
                    // Определяем тип
                    if (initPart.Contains("int[]")) typeMap[varName] = "int[]";
                    else if (initPart.Contains("float[]")) typeMap[varName] = "float[]";
                    else if (initPart.Contains("double[]")) typeMap[varName] = "double[]";
                    else if (initPart.Contains("string[]")) typeMap[varName] = "string[]";
                    else if (initPart.Contains("bool[]")) typeMap[varName] = "bool[]";
                    else if (initPart.Contains("int")) typeMap[varName] = "int";
                    else if (initPart.Contains("float")) typeMap[varName] = "float";
                    else if (initPart.Contains("double")) typeMap[varName] = "double";
                    else if (initPart.Contains("string")) typeMap[varName] = "string";
                    else if (initPart.Contains("bool")) typeMap[varName] = "bool";
                }
            }
        }
    }
    return typeMap;
}

/// <summary>
/// Подставляет новые значения входных переменных в модифицированный код.
/// Ищет строки инициализации (например, "int[] arr = { 2, 4, 6, 1 };")
/// и заменяет значения на новые из БД.
/// </summary>
private List<string> SubstituteInputValues(List<string> lines, Dictionary<string, (string Value, string Type, int LineNumber)> inputValues, Dictionary<string, string> variableTypes)
{
    var result = new List<string>();

    for (int i = 0; i < lines.Count; i++)
    {
        var line = lines[i].Trim();

        // Проверяем, является ли это строкой инициализации переменной
        if (line.Contains("=") && !line.StartsWith("//") && !line.StartsWith("using ") && !line.StartsWith("static void Main"))
        {
            var parts = line.Split('=', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                var decl = parts[0].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (decl.Length >= 2)
                {
                    var type = decl[0];
                    var name = decl[1].TrimEnd(';');

                    if (inputValues.TryGetValue(name, out var inputValue))
                    {
                        // Формируем новое значение
                        string newValue;
                        if (type.Contains("[]"))
                        {
                            // Массив: { 2, 4, 6, 1, 3 }
                            newValue = $"{{ {inputValue.Value} }}";
                        }
                        else
                        {
                            // Скаляр: "value", 'c', etc.
                            if (type == "string")
                                newValue = $"\"{inputValue.Value}\"";
                            else if (type == "char")
                                newValue = $"'{inputValue.Value}'";
                            else
                                newValue = inputValue.Value;
                        }

                        // Заменяем часть после =
                        var assignIndex = lines[i].IndexOf('=');
                        var prefix = lines[i].Substring(0, assignIndex + 1);
                        lines[i] = $"{prefix} {newValue};";
                        _logger.LogInformation($"Substituted variable '{name}' with value '{newValue}' at line {i + 1}");
                    }
                }
            }
        }

        result.Add(lines[i]);
    }

    return result;
}

private string DetermineTypeCast(string variableName, Dictionary<string, string> variableTypes)
{
    // Сначала проверяем точное совпадение
    if (variableTypes.TryGetValue(variableName, out var type))
        return BuildTypeCast(type, false);

    // Если нет точного совпадения, пробуем извлечь базовую переменную из индекса:
    // arr[j] → arr, arr[j+1] → arr
    var bracketMatch = System.Text.RegularExpressions.Regex.Match(variableName, @"^(\w+)\[");
    if (bracketMatch.Success)
    {
        var baseName = bracketMatch.Groups[1].Value;
        if (variableTypes.TryGetValue(baseName, out var baseType))
            // Элемент массива — скаляр, поэтому false
            return BuildTypeCast(baseType, true);
    }

    return "";
}

private string BuildTypeCast(string type, bool isElementAccess)
{
    if (isElementAccess)
    {
        // Элемент массива — убираем []
        var scalarType = type.Replace("[]", "").Replace("[,]", "");
        return scalarType switch
        {
            "int" => "(int)",
            "float" => "(float)",
            "double" => "(double)",
            "char" => "(char)",
            "string" => "(string)",
            "bool" => "(bool)",
            "long" => "(long)",
            _ => ""
        };
    }

    if (type.EndsWith("[]"))
        return $"({type})";
    if (type.EndsWith("[,]"))
        return $"({type})";

    // Скалярные типы
    return type switch
    {
        "int" => "(int)",
        "float" => "(float)",
        "double" => "(double)",
        "char" => "(char)",
        "string" => "(string)",
        "bool" => "(bool)",
        "long" => "(long)",
        _ => ""
    };
}

        public async Task<string?> GetAlgorithmPictureUrlAsync(int algoId)
        {
            try
            {
                var algorithm = await _context.Algorithms.FindAsync(algoId);
                if (algorithm == null || string.IsNullOrEmpty(algorithm.PseudoCode))
                {
                    return null;
                }

                var picturePath = algorithm.PseudoCode;
                if (!System.IO.File.Exists(picturePath))
                {
                    _logger.LogWarning($"Picture file not found for algoId {algoId}: {picturePath}");
                    return null;
                }

                var imageBytes = await System.IO.File.ReadAllBytesAsync(picturePath);
                if (imageBytes == null || imageBytes.Length == 0)
                {
                    return null;
                }

                // Определяем тип контента по расширению файла
                string contentType;
                var extension = System.IO.Path.GetExtension(picturePath).ToLowerInvariant();
                switch (extension)
                {
                    case ".png": contentType = "image/png"; break;
                    case ".gif": contentType = "image/gif"; break;
                    case ".bmp": contentType = "image/bmp"; break;
                    case ".webp": contentType = "image/webp"; break;
                    default: contentType = "image/jpeg"; break;
                }

                string base64Image = Convert.ToBase64String(imageBytes);
                return $"data:{contentType};base64,{base64Image}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting picture URL for algoId {AlgoId}", algoId);
                return null;
            }
        }
    }
}
