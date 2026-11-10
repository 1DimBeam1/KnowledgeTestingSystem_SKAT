namespace KnowledgeTestingSystem.Web.Data.Models;

public partial class AlgorithmStep
{
    public int AlgoId { get; set; }
    public int AlgoStep { get; set; }
    public string StepDescription { get; set; } = string.Empty;
    public string DisplayStepNumber { get; set; } = string.Empty;
    public int PseudoCodeLine { get; set; }  // Номер строки псевдокода (1-based)
    public float Difficult { get; set; }

    public virtual Algorithm? Algo { get; set; }
    public virtual ICollection<TrackedVariable>? TrackedVariables { get; set; }
}
