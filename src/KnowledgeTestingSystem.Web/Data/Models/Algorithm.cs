namespace KnowledgeTestingSystem.Web.Data.Models;

public partial class Algorithm
{
    public int AlgoId { get; set; }
    public string SrcPath { get; set; } = string.Empty;
    public string PseudoCode { get; set; } = string.Empty;  // Многострочный псевдокод (1 строка = 1 шаг)
    public string AlgoName { get; set; } = string.Empty;

    public virtual ICollection<AlgorithmStep>? AlgorithmSteps { get; set; }
    public virtual ICollection<Test>? Tests { get; set; }
}
