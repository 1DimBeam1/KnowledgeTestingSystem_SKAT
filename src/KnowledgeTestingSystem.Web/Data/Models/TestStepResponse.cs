namespace KnowledgeTestingSystem.Web.Data.Models;

public partial class TestStepResponse
{
    public int Id { get; set; }  // PK, IDENTITY
    public int TestId { get; set; }
    public int AlgoId { get; set; }  // FK из Test, не часть PK
    public int AlgoStep { get; set; }
    public int CorrectCount { get; set; }
    public int IncorrectCount { get; set; }
}
