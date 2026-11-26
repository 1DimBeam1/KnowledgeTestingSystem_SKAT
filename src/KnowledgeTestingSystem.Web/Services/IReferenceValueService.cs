using KnowledgeTestingSystem.Web.Data.Models;

namespace KnowledgeTestingSystem.Web.Services;

/// <summary>
/// Сервис для работы с эталонными (reference) значениями переменных.
/// Вычисляет эталонные значения при создании теста (без пользовательских данных)
/// и загружает их из БД во время оценки.
/// </summary>
public interface IReferenceValueService
{
    /// <summary>
    /// Вычисляет и сохраняет эталонные значения для теста.
    /// Выполняет инструментированный код с пустыми пользовательскими данными.
    /// </summary>
    /// <param name="algoId">ID алгоритма</param>
    /// <param name="testId">ID теста</param>
    /// <returns>Список сохранённых эталонных значений</returns>
    Task<List<ReferenceValue>> ComputeAndSaveReferenceValuesAsync(int algoId, int testId);

    /// <summary>
    /// Загружает эталонные значения для теста из БД.
    /// </summary>
    /// <param name="testId">ID теста</param>
    /// <returns>Список эталонных значений, либо null если не найдены</returns>
    Task<List<ReferenceValue>?> GetReferenceValuesAsync(int testId);

    /// <summary>
    /// Проверяет наличие эталонных значений для теста.
    /// </summary>
    /// <param name="testId">ID теста</param>
    /// <returns>true если эталонные значения существуют</returns>
    Task<bool> HasReferenceValuesAsync(int testId);

    /// <summary>
    /// Вычисляет эталонные значения с подстановкой user_value при mismatch.
    /// Используется для partial credit: если пользователь ошибся на шаге N,
    /// его значение подставляется в эталон для шага N+1.
    /// </summary>
    /// <param name="testId">ID теста</param>
    /// <param name="substitutionMap">Словарь подстановок (Step, VarName) → user_value</param>
    /// <returns>Список обновлённых эталонных значений</returns>
    Task<List<ReferenceValue>> ComputeReferenceValuesWithSubstitutionAsync(
        int testId,
        Dictionary<(int Step, string VarName), string> substitutionMap);
}
