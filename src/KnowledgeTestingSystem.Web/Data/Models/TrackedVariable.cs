namespace KnowledgeTestingSystem.Web.Data.Models;

public partial class TrackedVariable
{
    public int Id { get; set; }  // PK, IDENTITY
    public int AlgoStep { get; set; }
    public int AlgoId { get; set; }
    public int LineNumber { get; set; }
    public string VarType { get; set; } = string.Empty;
    public string VarName { get; set; } = string.Empty;
    public int? Sequence { get; set; }  // Опциональное поле для порядка

    public virtual AlgorithmStep? AlgorithmStep { get; set; }
}
