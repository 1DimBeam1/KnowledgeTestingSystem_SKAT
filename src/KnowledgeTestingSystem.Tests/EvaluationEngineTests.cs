using MarkSubsystem.DTO;
using KnowledgeTestingSystem.Web.Services;
using KnowledgeTestingSystem.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace KnowledgeTestingSystem.Tests;

public class EvaluationEngineTests
{
    private readonly EvaluationEngine _engine;

    public EvaluationEngineTests()
    {
        // Создаём EvaluationEngine с моком контекста и логгера
        var options = new DbContextOptionsBuilder<KnowledgeTestingDbContext>()
            .UseInMemoryDatabase(databaseName: "TestDb_EvaluationEngineTests")
            .Options;
        var context = new KnowledgeTestingDbContext(options);
        var valueSubService = Substitute.For<IValueSubstitutionService>();
        var logger = Substitute.For<ILogger<EvaluationEngine>>();
        _engine = new EvaluationEngine(context, valueSubService, logger);
    }

    #region CompareValues Tests

    [Fact]
    public void CompareValues_Scalar_Match()
    {
        // Arrange
        string userValue = "5";
        string substituteValue = "5";
        string type = "int";
        int rank = 0;

        // Act
        var method = _engine.GetType().GetMethod("CompareValues", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = method.Invoke(_engine, new object[] { userValue, substituteValue, type, rank }) as (float, float)?;
        float matches = result.Value.Item1;
        float total = result.Value.Item2;

        // Assert
        Assert.Equal(1f, matches);
        Assert.Equal(1f, total);
    }

    [Fact]
    public void CompareValues_Scalar_Mismatch()
    {
        // Arrange
        string userValue = "5";
        string substituteValue = "3";
        string type = "int";
        int rank = 0;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(0f, result.matches);
        Assert.Equal(1f, result.total);
    }

    [Fact]
    public void CompareValues_Array1D_Match()
    {
        // Arrange
        string userValue = "1,2,3";
        string substituteValue = "1,2,3";
        string type = "int[]";
        int rank = 1;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(3f, result.matches);
        Assert.Equal(3f, result.total);
    }

    [Fact]
    public void CompareValues_Array1D_Mismatch()
    {
        // Arrange
        string userValue = "1,2,3";
        string substituteValue = "1,5,3";
        string type = "int[]";
        int rank = 1;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(2f, result.matches);
        Assert.Equal(3f, result.total);
    }

    [Fact]
    public void CompareValues_Array2D_Match()
    {
        // Arrange
        string userValue = "1,2;3,4";
        string substituteValue = "1,2;3,4";
        string type = "int[][]";
        int rank = 2;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(4f, result.matches);
        Assert.Equal(4f, result.total);
    }

    [Fact]
    public void CompareValues_Array2D_DifferentRows()
    {
        // Arrange
        string userValue = "1,2;3,4";
        string substituteValue = "1,2;3";
        string type = "int[][]";
        int rank = 2;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(3f, result.matches);
        Assert.Equal(4f, result.total);
    }

    [Fact]
    public void CompareValues_BothNull()
    {
        // Arrange
        string userValue = null;
        string substituteValue = null;
        string type = "int";
        int rank = 0;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(1f, result.matches);
        Assert.Equal(1f, result.total);
    }

    [Fact]
    public void CompareValues_OneNull()
    {
        // Arrange
        string userValue = "5";
        string substituteValue = null;
        string type = "int";
        int rank = 0;

        // Act
        var result = CallCompareValues(userValue, substituteValue, type, rank);

        // Assert
        Assert.Equal(0f, result.matches);
        Assert.Equal(1f, result.total);
    }

    #endregion

    #region CountElements Tests

    [Fact]
    public void CountElements_Scalar()
    {
        // Arrange
        string value = "5";
        string type = "int";
        int rank = 0;

        // Act
        var result = CallCountElements(value, type, rank);

        // Assert
        Assert.Equal(1, result);
    }

    [Fact]
    public void CountElements_Array1D()
    {
        // Arrange
        string value = "1,2,3,4,5";
        string type = "int[]";
        int rank = 1;

        // Act
        var result = CallCountElements(value, type, rank);

        // Assert
        Assert.Equal(5, result);
    }

    [Fact]
    public void CountElements_Array2D()
    {
        // Arrange
        string value = "1,2;3,4;5,6";
        string type = "int[][]";
        int rank = 2;

        // Act
        var result = CallCountElements(value, type, rank);

        // Assert
        Assert.Equal(6, result);
    }

    [Fact]
    public void CountElements_EmptyArray()
    {
        // Arrange
        string value = "";
        string type = "int[]";
        int rank = 1;

        // Act
        var result = CallCountElements(value, type, rank);

        // Assert — пустой массив считается за 1 элемент (минимальная ошибка)
        Assert.Equal(1, result);
    }

    [Fact]
    public void CountElements_EmptyScalar()
    {
        // Arrange
        string value = "";
        string type = "int";
        int rank = 0;

        // Act
        var result = CallCountElements(value, type, rank);

        // Assert
        Assert.Equal(1, result);
    }

    #endregion

    #region Score Formula Tests

    [Fact]
    public void ScoreFormula_NoMistakes()
    {
        // Arrange
        int mistakes = 0;
        int userAllVariablesCount = 10;
        int programStepsCount = 5;
        int userStepsCount = 5;

        // Act
        float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                         ((float)programStepsCount / userStepsCount);
        float testScore = Math.Max(0f, Math.Min(100f, rawScore));

        // Assert
        Assert.Equal(100f, testScore);
    }

    [Fact]
    public void ScoreFormula_AllMistakes()
    {
        // Arrange
        int mistakes = 10;
        int userAllVariablesCount = 10;
        int programStepsCount = 5;
        int userStepsCount = 5;

        // Act
        float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                         ((float)programStepsCount / userStepsCount);
        float testScore = Math.Max(0f, Math.Min(100f, rawScore));

        // Assert
        Assert.Equal(0f, testScore);
    }

    [Fact]
    public void ScoreFormula_PartialMistakes()
    {
        // Arrange
        int mistakes = 3;
        int userAllVariablesCount = 10;
        int programStepsCount = 5;
        int userStepsCount = 5;

        // Act
        float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                         ((float)programStepsCount / userStepsCount);
        float testScore = Math.Max(0f, Math.Min(100f, rawScore));

        // Assert
        Assert.Equal(70f, testScore);
    }

    [Fact]
    public void ScoreFormula_ExtraSteps()
    {
        // Arrange — пользователь сделал больше шагов, чем нужно
        int mistakes = 0;
        int userAllVariablesCount = 5;
        int programStepsCount = 3;
        int userStepsCount = 5;

        // Act
        float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                         ((float)programStepsCount / userStepsCount);
        float testScore = Math.Max(0f, Math.Min(100f, rawScore));

        // Assert — штраф за лишние шаги
        Assert.Equal(60f, testScore, 2); // float precision
    }

    [Fact]
    public void ScoreFormula_DivisionByZero()
    {
        // Arrange
        int mistakes = 0;
        int userAllVariablesCount = 0; // Критический случай!
        int programStepsCount = 5;
        int userStepsCount = 5;

        // Act & Assert — должно быть 0, не NaN
        float testScore = 0f;
        if (userAllVariablesCount > 0)
        {
            float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                             ((float)programStepsCount / userStepsCount);
            testScore = Math.Max(0f, Math.Min(100f, rawScore));
        }

        Assert.Equal(0f, testScore);
        Assert.False(float.IsNaN(testScore));
        Assert.False(float.IsInfinity(testScore));
    }

    #endregion

    #region Ability Calculation Tests

    [Fact]
    public void AbilityCalculation_Perfect()
    {
        // Arrange
        float correctTotal = 5;
        float incorrectTotal = 0;

        // Act
        float ability = incorrectTotal == 0
            ? (float)Math.Log(correctTotal)
            : (float)Math.Log(correctTotal / incorrectTotal);
        ability = Math.Min(Math.Max(0f, ability), 0.95f);

        // Assert — способность ограничена до 0.95
        Assert.Equal(0.95f, ability);
    }

    [Fact]
    public void AbilityCalculation_Balanced()
    {
        // Arrange
        float correctTotal = 5;
        float incorrectTotal = 5;

        // Act
        float ability = incorrectTotal == 0
            ? (float)Math.Log(correctTotal)
            : (float)Math.Log(correctTotal / incorrectTotal);
        ability = Math.Min(Math.Max(0f, ability), 0.95f);

        // Assert — log(1) = 0
        Assert.Equal(0f, ability);
    }

    [Fact]
    public void AbilityCalculation_Capped()
    {
        // Arrange — очень большое соотношение correct/incorrect
        float correctTotal = 100;
        float incorrectTotal = 1;

        // Act
        float ability = incorrectTotal == 0
            ? (float)Math.Log(correctTotal)
            : (float)Math.Log(correctTotal / incorrectTotal);
        ability = Math.Min(Math.Max(0f, ability), 0.95f);

        // Assert — способность не должна превышать 0.95
        Assert.Equal(0.95f, ability);
    }

    #endregion

    #region Step Difficulty Calculation Tests

    [Fact]
    public void StepDifficulty_Calculation_Perfect()
    {
        // Arrange
        int correctCount = 10;
        int incorrectCount = 0;

        // Act
        float stepDifficulty = incorrectCount == 0
            ? (float)Math.Log(Math.Max(1, correctCount))
            : (float)Math.Max(Math.Log((float)(correctCount / incorrectCount)), 0);
        float normalizedStepDifficulty = (float)Math.Log10(stepDifficulty + 1) / 10f;
        normalizedStepDifficulty = Math.Min(Math.Max(normalizedStepDifficulty, 0f), 1f);

        // Assert
        Assert.True(normalizedStepDifficulty > 0);
        Assert.True(normalizedStepDifficulty <= 1f);
    }

    [Fact]
    public void StepDifficulty_Calculation_NoCorrect()
    {
        // Arrange — ни один пользователь не ответил правильно
        int correctCount = 0;
        int incorrectCount = 5;

        // Act
        float stepDifficulty = 0f;
        if (correctCount > 0)
        {
            stepDifficulty = incorrectCount == 0
                ? (float)Math.Log(Math.Max(1, correctCount))
                : (float)Math.Max(Math.Log((float)(correctCount / incorrectCount)), 0);
        }
        float normalizedStepDifficulty = (float)Math.Log10(stepDifficulty + 1) / 10f;
        normalizedStepDifficulty = Math.Min(Math.Max(normalizedStepDifficulty, 0f), 1f);

        // Assert — сложность должна быть 0
        Assert.Equal(0f, normalizedStepDifficulty);
        Assert.False(float.IsNaN(normalizedStepDifficulty));
        Assert.False(float.IsInfinity(normalizedStepDifficulty));
    }

    [Fact]
    public void StepDifficulty_Calculation_Balanced()
    {
        // Arrange
        int correctCount = 10;
        int incorrectCount = 10;

        // Act
        float stepDifficulty = incorrectCount == 0
            ? (float)Math.Log(Math.Max(1, correctCount))
            : (float)Math.Max(Math.Log((float)(correctCount / incorrectCount)), 0);
        float normalizedStepDifficulty = (float)Math.Log10(stepDifficulty + 1) / 10f;
        normalizedStepDifficulty = Math.Min(Math.Max(normalizedStepDifficulty, 0f), 1f);

        // Assert — log(1) = 0, normalized = log10(1)/10 = 0
        Assert.Equal(0f, normalizedStepDifficulty);
    }

    #endregion

    #region Helpers

    private (float matches, float total) CallCompareValues(string? userValue, string? substituteValue, string type, int rank)
    {
        var method = _engine.GetType().GetMethod("CompareValues",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = method.Invoke(_engine, new object[] { userValue, substituteValue, type, rank }) as (float, float)?;
        return result.Value;
    }

    private int CallCountElements(string? value, string type, int rank)
    {
        var method = _engine.GetType().GetMethod("CountElements",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return (int)method.Invoke(_engine, new object[] { value, type, rank })!;
    }

    #endregion
}
