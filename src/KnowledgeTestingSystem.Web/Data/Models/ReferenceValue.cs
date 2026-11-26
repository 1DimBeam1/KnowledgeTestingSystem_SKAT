namespace KnowledgeTestingSystem.Web.Data.Models;

/// <summary>
/// Эталонные (reference) значения переменных, вычисленные при выполнении
/// инструментированного алгоритма без пользовательского ввода.
/// Сохраняются один раз при создании теста и используются для сравнения.
/// </summary>
public partial class ReferenceValue
{
    public int Id { get; set; }

    /// <summary>
    /// FK к таблице tests
    /// </summary>
    public int TestId { get; set; }

    /// <summary>
    /// Номер шага алгоритма (соответствует Step в SubstitutedVariableValue)
    /// </summary>
    public int Step { get; set; }

    /// <summary>
    /// ID хита трекера (из вывода instrumented кода)
    /// </summary>
    public int TrackerHitId { get; set; }

    /// <summary>
    /// Имя переменной (например, "x", "arr[i]")
    /// </summary>
    public string VarName { get; set; } = string.Empty;

    /// <summary>
    /// Тип переменной (например, "int", "string", "bool")
    /// </summary>
    public string VarType { get; set; } = string.Empty;

    /// <summary>
    /// Ранг массива (0 = скаляр, 1 = 1D, 2 = 2D)
    /// </summary>
    public int Rank { get; set; }

    /// <summary>
    /// Эталонное значение переменной как строка
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Связь с тестом
    /// </summary>
    public virtual Test? Test { get; set; }
}
