namespace KnowledgeTestingSystem.Web.Data.Models;

[Obsolete("Legacy model, use TrackedVariable instead. This model is not used in the codebase.")]
public partial class TrackVariable
{
    public int Sequence { get; set; }
    public int AlgoId { get; set; }
    public int LineNumber { get; set; }
    public string VarType { get; set; } = null!;
    public string VarName { get; set; } = null!;
    public int Step { get; set; }

    public virtual AlgoStep AlgorithmStep { get; set; } = null!;
}
