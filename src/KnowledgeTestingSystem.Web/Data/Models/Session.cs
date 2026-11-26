namespace KnowledgeTestingSystem.Web.Data.Models;

public partial class Session
{
    public int SessionId { get; set; }
    public float Difficult { get; set; } = 0.5f;
    public DateTime DateStart { get; set; }
    public DateTime DateFinish { get; set; }
    public TimeSpan Time { get; set; }
    public bool IsControlType { get; set; } = true;
    public bool IsTrainingType { get; set; } = false;

    public virtual ICollection<Grade> Grades { get; set; } = new List<Grade>();
    public virtual ICollection<SessionTest> SessionTests { get; set; } = new List<SessionTest>();
    public virtual ICollection<SolutionsByProgram> SolutionsByPrograms { get; set; } = new List<SolutionsByProgram>();
    public virtual ICollection<SolutionsByUser> SolutionsByUsers { get; set; } = new List<SolutionsByUser>();
    public virtual ICollection<Group> Groups { get; set; } = new List<Group>();
}
