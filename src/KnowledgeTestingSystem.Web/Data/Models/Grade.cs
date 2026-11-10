namespace KnowledgeTestingSystem.Web.Data.Models;

/// <summary>
/// Оценка пользователя за сессию тестирования.
/// </summary>
public partial class Grade
{
    public int UserId { get; set; }
    public int SessionId { get; set; }
    public float Mark { get; set; }
    public DateTime Datetime { get; set; }

    /// <summary>
    /// Токен конкурентности для оптимистичной блокировки.
    /// Инкрементируется при каждом обновлении оценки.
    /// </summary>
    public int ConcurrencyToken { get; set; }

    public virtual Session Session { get; set; } = null!;
    public virtual User User { get; set; } = null!;
}
