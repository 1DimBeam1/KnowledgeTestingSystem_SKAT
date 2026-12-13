using InterpretatorService.Interfaces;
using KnowledgeTestingSystem.Web.Data.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

namespace KnowledgeTestingSystem.Web.Services;

/// <summary>
/// Сервис подстановки значений переменных. Выполняет модифицированный C#-код алгоритма
/// с пользовательскими данными и возвращает результаты выполнения.
/// </summary>
public class ValueSubstitutionService : IValueSubstitutionService
{
    private readonly string _storageDirectory;
    private readonly IInterpreterService _interpreterService;
    private readonly ILogger<ValueSubstitutionService> _logger;
    private readonly int _timeoutSeconds;

    public ValueSubstitutionService(
        IInterpreterService interpreterService,
        ILogger<ValueSubstitutionService> logger,
        IConfiguration configuration)
    {
        _interpreterService = interpreterService;
        _logger = logger;
        var storageSubdir = configuration.GetValue<string>("Storage:Directory") ?? "code_files";
        _storageDirectory = Path.Combine(Directory.GetCurrentDirectory(), storageSubdir);
        _timeoutSeconds = configuration.GetValue<int>("Interpreter:TimeoutSeconds", 15);
    }

    public async Task<SubstituteValueResult> SubstituteValuesAsync(
        int codeId,
        int testId,
        List<(int Sequence, int LineNumber, string VariableName, string VariableValue)> userData)
    {
        var result = new SubstituteValueResult();

        try
        {
            // Создаем директорию если не существует
            if (!System.IO.Directory.Exists(_storageDirectory))
                System.IO.Directory.CreateDirectory(_storageDirectory);

            // Формируем пути к файлам
            string userDataPath = Path.Combine(_storageDirectory, $"{codeId}_{testId}_userdata.txt");
            string modifiedCodePath = Path.Combine(_storageDirectory, $"test{codeId}_{testId}modified.cs");

            // Проверяем существование модифицированного файла
            if (!System.IO.File.Exists(modifiedCodePath))
            {
                var error = $"Modified code file not found: {modifiedCodePath}";
                _logger.LogWarning(error);
                result.IsSuccessful = false;
                result.ErrorOutput = error;
                return result;
            }

            // Сохраняем пользовательские данные в TXT-файл (tracker читает TXT: step trackerId varName value)
            // Для пустого userData (получение эталонных значений программы) файл не создаём
            if (userData != null && userData.Any())
            {
                var lines = userData
                    .Select(u => $"{u.Sequence} {u.LineNumber} {u.VariableName} {u.VariableValue}");
                await System.IO.File.WriteAllTextAsync(userDataPath, string.Join("\n", lines));
            }

            // Выполняем модифицированный код с ограничением по времени (настраивается через appsettings.json)
            var executionTask = _interpreterService.ExecuteCodeAsync(modifiedCodePath);
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(_timeoutSeconds));
            var completedTask = await Task.WhenAny(executionTask, timeoutTask);

            if (completedTask == timeoutTask)
            {
                var error = "Code execution exceeded timeout (15 seconds).";
                _logger.LogWarning(error);
                result.IsSuccessful = false;
                result.ErrorOutput = error;
                return result;
            }

            var executionResult = await executionTask;

            // Проверяем успешность выполнения
            if (!executionResult.IsSuccessful)
            {
                var error = $"Code execution failed: {executionResult.ErrorOutput ?? "Unknown error"}";
                _logger.LogWarning(error);
                result.IsSuccessful = false;
                result.ErrorOutput = error;
                return result;
            }

            // Парсим values и mismatches из StandardOutput (in-memory)
            var values = new List<SubstitutedVariableValue>();
            var mismatches = new List<Mismatch>();
            var programSteps = new List<int>();

            if (!string.IsNullOrEmpty(executionResult.StandardOutput))
            {
                var outputLines = executionResult.StandardOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in outputLines)
                {
                    if (line.StartsWith("MISMATCH://"))
                    {
                        // Mismatch line: MISMATCH://step//trackerId//varName//expected//actual
                        var mismatchContent = line.Substring("MISMATCH://".Length);
                        var parts = mismatchContent.Split("//", StringSplitOptions.None);
                        if (parts.Length >= 5 &&
                            int.TryParse(parts[0], out int step) &&
                            int.TryParse(parts[1], out int lineNumber) &&
                            int.TryParse(parts[2], out int trackerNumber))
                        {
                            mismatches.Add(new Mismatch
                            {
                                Step = step,
                                LineNumber = lineNumber,
                                Expected = parts.Length >= 6 ? parts[4] : (parts.Length >= 5 ? parts[3] : string.Empty),
                                Actual = parts.Length >= 6 ? parts[5] : (parts.Length >= 5 ? parts[4] : string.Empty)
                            });
                        }
                    }
                    else
                    {
                        // Value line: step//trackerId//varName//type//rank//value
                        var parts = line.Split("//", StringSplitOptions.None);
                        if (parts.Length >= 6 &&
                            int.TryParse(parts[0], out int step) &&
                            int.TryParse(parts[4], out int rank) &&
                            int.TryParse(parts[1], out int trackerHitId))
                        {
                            values.Add(new SubstitutedVariableValue
                            {
                                Step = step,
                                TrackerHitId = trackerHitId,
                                VariableName = parts[2],
                                Type = parts[3],
                                Rank = rank,
                                Value = parts[5]
                            });
                            programSteps.Add(step);
                        }
                    }
                }
            }
            programSteps = programSteps.Distinct().ToList();

            // Анализируем шаги
            var userSteps = userData.Select(u => u.Sequence).Distinct().OrderBy(s => s).ToList();

            result.IsSuccessful = true;
            result.Values = values;
            result.Mismatches = mismatches;
            result.ProgramSteps = programSteps;
            result.UserSteps = userSteps;

            _logger.LogInformation(
                "Substitute values completed for codeId={CodeId}, testId={TestId}: {ValueCount} values, {MismatchCount} mismatches",
                codeId, testId, values.Count, mismatches.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in substitute values for codeId={CodeId}, testId={TestId}", codeId, testId);
            result.IsSuccessful = false;
            result.ErrorOutput = ex.Message;
        }

        return result;
    }
}
