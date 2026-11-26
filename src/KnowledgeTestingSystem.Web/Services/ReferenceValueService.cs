using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KnowledgeTestingSystem.Web.Services;

/// <summary>
/// Реализация сервиса для работы с эталонными значениями.
/// Вычисляет эталонные значения при создании теста и загружает их из БД при оценке.
/// </summary>
public class ReferenceValueService : IReferenceValueService
{
    private readonly KnowledgeTestingDbContext _context;
    private readonly IValueSubstitutionService _valueSubstitutionService;
    private readonly ILogger<ReferenceValueService> _logger;

    public ReferenceValueService(
        KnowledgeTestingDbContext context,
        IValueSubstitutionService valueSubstitutionService,
        ILogger<ReferenceValueService> logger)
    {
        _context = context;
        _valueSubstitutionService = valueSubstitutionService;
        _logger = logger;
    }

    /// <summary>
    /// Вычисляет и сохраняет эталонные значения для теста.
    /// Выполняет инструментированный код с пустыми пользовательскими данными.
    /// </summary>
    public async Task<List<ReferenceValue>> ComputeAndSaveReferenceValuesAsync(int algoId, int testId)
    {
        _logger.LogInformation("Вычисление эталонных значений для algoId={AlgoId}, testId={TestId}", algoId, testId);

        // Выполняем инструментированный код с пустыми пользовательскими данными
        var substituteResult = await _valueSubstitutionService.SubstituteValuesAsync(
            algoId, testId, new List<(int Sequence, int LineNumber, string VariableName, string VariableValue)>());

        if (!substituteResult.IsSuccessful)
        {
            var errorMessage = $"Не удалось вычислить эталонные значения: {substituteResult.ErrorOutput}";
            _logger.LogError("Не удалось вычислить эталонные значения для testId={TestId}: {Error}", testId, substituteResult.ErrorOutput);
            throw new InvalidOperationException(errorMessage);
        }

        if (!substituteResult.Values.Any())
        {
            var errorMessage = $"Не найдено эталонных значений для testId={testId}";
            _logger.LogWarning(errorMessage);
            throw new InvalidOperationException(errorMessage);
        }

        // Удаляем старые эталонные значения если существуют
        await DeleteReferenceValuesAsync(testId);

        // Создаём записи ReferenceValue
        var referenceValues = substituteResult.Values.Select(v => new ReferenceValue
        {
            TestId = testId,
            Step = v.Step,
            TrackerHitId = v.TrackerHitId,
            VarName = v.VariableName,
            VarType = v.Type,
            Rank = v.Rank,
            Value = v.Value
        }).ToList();

        _context.ReferenceValues.AddRange(referenceValues);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Сохранено {Count} эталонных значений для testId={TestId}",
            referenceValues.Count, testId);

        return referenceValues;
    }

    /// <summary>
    /// Загружает эталонные значения для теста из БД.
    /// </summary>
    public async Task<List<ReferenceValue>?> GetReferenceValuesAsync(int testId)
    {
        var referenceValues = await _context.ReferenceValues
            .Where(rv => rv.TestId == testId)
            .OrderBy(rv => rv.Step)
            .ThenBy(rv => rv.TrackerHitId)
            .ToListAsync();

        return referenceValues.Any() ? referenceValues : null;
    }

    /// <summary>
    /// Проверяет наличие эталонных значений для теста.
    /// </summary>
    public async Task<bool> HasReferenceValuesAsync(int testId)
    {
        return await _context.ReferenceValues
            .AnyAsync(rv => rv.TestId == testId);
    }

    /// <summary>
    /// Удаляет эталонные значения для теста.
    /// </summary>
    private async Task DeleteReferenceValuesAsync(int testId)
    {
        var existingValues = await _context.ReferenceValues
            .Where(rv => rv.TestId == testId)
            .ToListAsync();

        if (existingValues.Any())
        {
            _context.ReferenceValues.RemoveRange(existingValues);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Удалено {Count} старых эталонных значений для testId={TestId}", existingValues.Count, testId);
        }
    }

    /// <summary>
    /// Вычисляет эталонные значения с подстановкой user_value при mismatch.
    /// Используется для partial credit: если пользователь ошибся на шаге N,
    /// его значение подставляется в эталон для шага N+1.
    /// </summary>
    public async Task<List<ReferenceValue>> ComputeReferenceValuesWithSubstitutionAsync(
        int testId,
        Dictionary<(int Step, string VarName), string> substitutionMap)
    {
        _logger.LogInformation("Вычисление эталонных значений с подстановкой для testId={TestId}, substitutionCount={Count}", 
            testId, substitutionMap.Count);

        // Загружаем текущие эталонные значения
        var referenceValues = await _context.ReferenceValues
            .Where(rv => rv.TestId == testId)
            .OrderBy(rv => rv.Step)
            .ThenBy(rv => rv.TrackerHitId)
            .ToListAsync();

        if (!referenceValues.Any())
        {
            var errorMessage = $"Эталонные значения не найдены для testId={testId}";
            _logger.LogError(errorMessage);
            throw new InvalidOperationException(errorMessage);
        }

        // Применяем подстановки: заменяем Value в эталоне на user_value
        var updatedValues = referenceValues.Select(rv => new ReferenceValue
        {
            Id = rv.Id,
            TestId = rv.TestId,
            Step = rv.Step,
            TrackerHitId = rv.TrackerHitId,
            VarName = rv.VarName,
            VarType = rv.VarType,
            Rank = rv.Rank,
            Value = substitutionMap.TryGetValue((rv.Step, rv.VarName), out var userValue) 
                ? userValue 
                : rv.Value
        }).ToList();

        // Удаляем старые значения и сохраняем обновлённые
        await DeleteReferenceValuesAsync(testId);
        _context.ReferenceValues.AddRange(updatedValues);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Сохранено {Count} обновлённых эталонных значений с подстановкой для testId={TestId}",
            updatedValues.Count, testId);

        return updatedValues;
    }
}
