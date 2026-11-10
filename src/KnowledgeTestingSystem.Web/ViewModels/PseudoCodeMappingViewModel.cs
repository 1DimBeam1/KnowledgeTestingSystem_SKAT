using System.ComponentModel.DataAnnotations;

namespace KnowledgeTestingSystem.Web.ViewModels;

/// <summary>
/// ViewModel для маппинга псевдокод-строка → код-строка
/// </summary>
public class PseudoCodeMappingViewModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int StepNumber { get; set; }
    public int PseudoCodeLine { get; set; }
    
    [Range(1, int.MaxValue, ErrorMessage = "Номер строки должен быть положительным")]
    public int LineNumberInCode { get; set; } = 1;
    
    [Required(ErrorMessage = "Укажите хотя бы одну переменную")]
    public string VariablesToTrackRaw { get; set; } = "";
    public string Description { get; set; } = "";
    
    public List<string> GetVariableList() =>
        VariablesToTrackRaw?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() ?? new List<string>();
}
