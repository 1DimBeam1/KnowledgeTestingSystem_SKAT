using System.Text;
using System.Text.Json;
using KnowledgeTestingSystem.Web.Data;
using KnowledgeTestingSystem.Web.Data.Models;
using MarkSubsystem.DTO;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace KnowledgeTestingSystem.Web.Services;

/// <summary>
/// РЇРґСЂРѕ СЃРёСЃС‚РµРјС‹ РѕС†РµРЅРёРІР°РЅРёСЏ. РћР±СЂР°Р±Р°С‚С‹РІР°РµС‚ СЂРµС€РµРЅРёСЏ РїРѕР»СЊР·РѕРІР°С‚РµР»СЏ, СЃСЂР°РІРЅРёРІР°РµС‚ СЃ СЌС‚Р°Р»РѕРЅРЅС‹РјРё,
/// РІС‹С‡РёСЃР»СЏРµС‚ РѕС†РµРЅРєРё, СЃРѕС…СЂР°РЅСЏРµС‚ СЂРµР·СѓР»СЊС‚Р°С‚С‹ Рё РѕР±РЅРѕРІР»СЏРµС‚ РїР°СЂР°РјРµС‚СЂС‹ РєР°С‡РµСЃС‚РІР°.
/// </summary>
public class EvaluationEngine : IEvaluationEngine
{
    private readonly KnowledgeTestingDbContext _context;
    private readonly IValueSubstitutionService _valueSubstitutionService;
    private readonly IReferenceValueService _referenceValueService;
    private readonly ILogger<EvaluationEngine> _logger;

    public EvaluationEngine(
        KnowledgeTestingDbContext context,
        IValueSubstitutionService valueSubstitutionService,
        IReferenceValueService referenceValueService,
        ILogger<EvaluationEngine> logger)
    {
        _context = context;
        _valueSubstitutionService = valueSubstitutionService;
        _referenceValueService = referenceValueService;
        _logger = logger;
    }

    public async Task<EvaluationResponseDto> EvaluateAsync(EvaluationRequestDto request)
    {
        Log.Information("Начало оценки для userId={UserId}, sessionId={SessionId}, testsCount={TestsCount}", 
            request.UserId, request.SessionId, request.Tests?.Count ?? 0);
        _logger.LogDebug($"Received request: {JsonSerializer.Serialize(request)}");

        var qualityUpdates = new List<UpdateStepResponseDto>();
        var response = new EvaluationResponseDto
        {
            Errors = request.Type == 0 ? new List<ErrorDto>() : null,
            Score = request.Type == 1 ? 0f : null
        };
        bool hasProcessedTests = false;
        var testScores = new List<float>();
        foreach (var test in request.Tests)
        {
            var testId = test.TestId;
            var userId = request.UserId;
            var sessionId = request.SessionId;

            _logger.LogDebug("Fetching test for testId={TestId}", testId);
            var testData = await _context.Tests.FirstOrDefaultAsync(t => t.TestId == testId);
            if (testData == null)
            {
                var errorMessage = $"Test not found: testId={testId}";
                _logger.LogError("Test not found: testId={TestId}", testId);
                if (request.Type == 0)
                {
                    response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                }
                continue;
            }
            _logger.LogDebug("Test data: TestId={TestId}, AlgoId={AlgoId}", testData.TestId, testData.AlgoId);

            hasProcessedTests = true;

            _logger.LogDebug("Fetching variables for algoId={AlgoId}", testData.AlgoId);
            var trackedVars = await _context.TrackedVariables
                .Where(tv => tv.AlgoId == testData.AlgoId)
                .OrderBy(tv => tv.Sequence)
                .ToListAsync();

            var algoVariables = trackedVars.Select(tv => new AlgoVariableDto
            {
                Sequence = (int)(tv.Sequence ?? 0),
                LineNumber = tv.LineNumber,
                VarName = tv.VarName,
                VarType = tv.VarType,
                Step = tv.AlgoStep
            }).ToList();

            if (!algoVariables.Any())
            {
                var errorMessage = $"No variables found for algoId={testData.AlgoId}";
                _logger.LogError("No variables found for algoId={AlgoId}", testData.AlgoId);
                if (request.Type == 0)
                {
                    response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                }
                continue;
            }
            _logger.LogDebug("Algo variables count: {Count}", algoVariables.Count);

            _logger.LogDebug("Fetching algo steps for algoId={AlgoId}", testData.AlgoId);
            var algoSteps = await _context.AlgorithmSteps
                .Where(a => a.AlgoId == testData.AlgoId)
                .OrderBy(a => a.AlgoStep)
                .ToListAsync();

            if (!algoSteps.Any())
            {
                var errorMessage = $"No algo steps found for algoId={testData.AlgoId}";
                _logger.LogError("No algo steps found for algoId={AlgoId}", testData.AlgoId);
                if (request.Type == 0)
                {
                    response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                }
                continue;
            }
            var stepDifficulties = algoSteps.ToDictionary(a => a.AlgoStep, a => a.Difficult);
            _logger.LogDebug("Fetched {Count} algo steps for algoId={AlgoId}", algoSteps.Count, testData.AlgoId);

            // РћРґРёРЅ Р·Р°РїСЂРѕСЃ Рє Р‘Р” РІРјРµСЃС‚Рѕ РґРІСѓС… (AnyAsync + AverageAsync)
            var userAbilities = await _context.UserTestAbilities
                .Where(uta => uta.UserId == userId)
                .Select(uta => uta.Ability)
                .ToListAsync();
            float userAbility = userAbilities.Any() ? userAbilities.Average() : 0f;
            _logger.LogDebug("User ability for userId={UserId}: {Ability}", userId, userAbility);

            var sequences = test.Variables
                .GroupBy(v => v.Sequence)
                .Select(g => new { Sequence = g.Key, Variables = g.ToList() })
                .OrderBy(g => g.Sequence)
                .ToList();

            _logger.LogDebug("User sequences for testId={TestId}: {Sequences}", testId, string.Join(",", sequences.Select(s => s.Sequence)));

            var stepToLineNumberMap = new Dictionary<int, int>();

            var validSequences = new List<(int Sequence, List<global::MarkSubsystem.DTO.VariableSubmissionDto> Variables)>();
            foreach (var sequence in sequences)
            {
                var step = sequence.Variables.First().Step;
                var algoVar = algoVariables.FirstOrDefault(av => av.Step == step);
                if (algoVar == null)
                {
                    var errorMessage = $"Invalid step for testId={testId}, sequence={sequence.Sequence}, step={step}";
                    _logger.LogError(errorMessage);
                    if (request.Type == 0)
                    {
                        response.Errors.Add(new ErrorDto
                        {
                            TestId = testId,
                            Sequence = sequence.Sequence,
                            Step = step,
                            Message = errorMessage
                        });
                    }
                    continue;
                }
                validSequences.Add((sequence.Sequence, sequence.Variables));
                if (!stepToLineNumberMap.ContainsKey(step))
                {
                    stepToLineNumberMap[step] = algoVar.LineNumber;
                }
            }

            var fileContent = new StringBuilder();
            var userDataList = new List<(int Sequence, int LineNumber, string VariableName, string VariableValue)>();
            // Словарь подстановок для partial credit: (Step, VarName) → user_value
            var substitutionMap = new Dictionary<(int Step, string VarName), string>();

            foreach (var (sequence, variables) in validSequences)
            {
                var step = variables.First().Step;
                var algoVar = algoVariables.First(av => av.Step == step);
                foreach (var variable in variables)
                {
                    fileContent.AppendLine($"{sequence} {algoVar.LineNumber} {variable.VariableName} {variable.VariableValue}");
                    userDataList.Add((sequence, algoVar.LineNumber, variable.VariableName, variable.VariableValue));
                }
            }

            var fileContentString = fileContent.ToString();
            _logger.LogDebug("Substitute-values data for testId={TestId}: {Count} entries", testId, userDataList.Count);

            // Р’С‹Р·С‹РІР°РµРј ValueSubstitutionService РЅР°РїСЂСЏРјСѓСЋ (Р·Р°РјРµРЅР° HTTP-РІС‹Р·РѕРІР°)
            _logger.LogDebug("Calling substitute-values for testId={TestId}, algoId={AlgoId}", testId, testData.AlgoId);
            var substituteResult = await _valueSubstitutionService.SubstituteValuesAsync(
                testData.AlgoId, testId, userDataList);

            if (!substituteResult.IsSuccessful)
            {
                var errorMessage = $"Substitute-values failed for testId={testId}: {substituteResult.ErrorOutput}";
                _logger.LogError("Substitute-values failed for testId={TestId}: {Error}", testId, substituteResult.ErrorOutput);
                if (request.Type == 0)
                {
                    response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                }
                continue;
            }
            _logger.LogDebug("Substitute-values response for testId={TestId}: {ValueCount} values, {MismatchCount} mismatches",
                testId, substituteResult.Values.Count, substituteResult.Mismatches.Count);

            // РџРѕР»СѓС‡Р°РµРј РёСЃС‚РёРЅРЅС‹Рµ Р·РЅР°С‡РµРЅРёСЏ РїСЂРѕРіСЂР°РјРјС‹ (РїСѓСЃС‚С‹Рµ РїРѕР»СЊР·РѕРІР°С‚РµР»СЊСЃРєРёРµ РґР°РЅРЅС‹Рµ)
            _logger.LogDebug("Fetching true program values for testId={TestId}", testId);
            var trueSubstituteResult = await _valueSubstitutionService.SubstituteValuesAsync(
                testData.AlgoId, testId, new List<(int, int, string, string)>());

            if (!trueSubstituteResult.IsSuccessful)
            {
                var errorMessage = $"True substitute-values failed for testId={testId}: {trueSubstituteResult.ErrorOutput}";
                _logger.LogError("True substitute-values failed for testId={TestId}: {Error}", testId, trueSubstituteResult.ErrorOutput);
                if (request.Type == 0)
                {
                    response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                }
                continue;
            }
            _logger.LogDebug("True substitute-values response for testId={TestId}: {ValueCount} values",
                testId, trueSubstituteResult.Values.Count);

            var stepResults = new List<StepResultDto>();
            var testStepResponses = new List<TestStepResponse>();
            int mistakes = 0;
            int userAllVariablesCount = 0;

            int programMaxStep = trueSubstituteResult.Values.Any() ? trueSubstituteResult.Values.Max(sv => sv.Step) : 0;
            int userMaxSequence = validSequences.Any() ? validSequences.Max(s => s.Sequence) : 0;

            var trueProgramSequences = trueSubstituteResult.Values
                .GroupBy(sv => sv.Step)
                .Select(g => new { Sequence = g.Key, Variables = g.ToList() })
                .OrderBy(g => g.Sequence)
                .ToList();

            // Р”РѕРїРѕР»РЅРёС‚РµР»СЊРЅС‹Рµ РїСЂРѕРІРµСЂРєРё РїРѕСЃР»РµРґРѕРІР°С‚РµР»СЊРЅРѕСЃС‚Рё С€Р°РіРѕРІ
            var userSteps = validSequences.Select(s => s.Sequence).OrderBy(s => s).ToList();
            var programSteps = trueProgramSequences.Select(s => s.Sequence).OrderBy(s => s).ToList();
            _logger.LogDebug($"User steps: [{string.Join(", ", userSteps)}]");
            _logger.LogDebug($"Program steps: [{string.Join(", ", programSteps)}]");

            // Р’Р·Р°РёРјРѕРёСЃРєР»СЋС‡Р°СЋС‰РёРµ РїСЂРѕРІРµСЂРєРё РїРѕСЃР»РµРґРѕРІР°С‚РµР»СЊРЅРѕСЃС‚Рё С€Р°РіРѕРІ
            // РџСЂРёРѕСЂРёС‚РµС‚ 1: РЅРµРїСЂР°РІРёР»СЊРЅР°СЏ РїРѕСЃР»РµРґРѕРІР°С‚РµР»СЊРЅРѕСЃС‚СЊ (РЅР°РёР±РѕР»РµРµ СЃРїРµС†РёС„РёС‡РЅР°СЏ)
            bool sequenceError = false;
            int firstMismatchIndex = -1;
            for (int i = 0; i < Math.Min(userSteps.Count, programSteps.Count); i++)
            {
                if (userSteps[i] != programSteps[i])
                {
                    sequenceError = true;
                    firstMismatchIndex = i;
                    _logger.LogDebug($"Sequence mismatch detected at index {i}: user step {userSteps[i]} vs program step {programSteps[i]}");
                    break;
                }
            }

            if (sequenceError && firstMismatchIndex >= 0)
            {
                // РћРЁРР‘РљРђ: РЅРµРїСЂР°РІРёР»СЊРЅР°СЏ РїРѕСЃР»РµРґРѕРІР°С‚РµР»СЊРЅРѕСЃС‚СЊ вЂ” РїРѕРјРµС‡Р°РµРј РІСЃРµ РїРѕСЃР»РµРґСѓСЋС‰РёРµ С€Р°РіРё РїСЂРѕРіСЂР°РјРјС‹
                for (int i = firstMismatchIndex; i < programSteps.Count; i++)
                {
                    var programSequence = trueProgramSequences.FirstOrDefault(ps => ps.Sequence == programSteps[i]);
                    if (programSequence != null)
                    {
                        int sequenceElementsCount = 0;
                        foreach (var programVar in programSequence.Variables)
                        {
                            sequenceElementsCount += CountElements(programVar.Value, programVar.Type, programVar.Rank);
                        }
                        mistakes += sequenceElementsCount;
                        _logger.LogDebug($">>> ADDING {sequenceElementsCount} MISTAKES for sequence error at program step {programSteps[i]}");
                    }
                }
            }
            else
            {
                // РџСЂРёРѕСЂРёС‚РµС‚ 2: РЅРµРґРѕСЂРµС€С‘РЅРЅР°СЏ Р·Р°РґР°С‡Р° (РјРµРЅСЊС€Рµ С€Р°РіРѕРІ)
                if (userSteps.Count < programSteps.Count)
                {
                    for (int i = userSteps.Count; i < programSteps.Count; i++)
                    {
                        var programSequence = trueProgramSequences.FirstOrDefault(ps => ps.Sequence == programSteps[i]);
                        if (programSequence != null)
                        {
                            int sequenceElementsCount = 0;
                            foreach (var programVar in programSequence.Variables)
                            {
                                sequenceElementsCount += CountElements(programVar.Value, programVar.Type, programVar.Rank);
                            }
                            mistakes += sequenceElementsCount;
                            _logger.LogDebug($">>> ADDING {sequenceElementsCount} MISTAKES for unsolved step {programSteps[i]}");
                        }
                    }
                }
                // РџСЂРёРѕСЂРёС‚РµС‚ 3: Р»РёС€РЅРёРµ С€Р°РіРё (Р±РѕР»СЊС€Рµ С€Р°РіРѕРІ)
                else if (userSteps.Count > programSteps.Count)
                {
                    for (int i = programSteps.Count; i < userSteps.Count; i++)
                    {
                        var userSequence = validSequences.FirstOrDefault(us => us.Sequence == userSteps[i]);
                        if (userSequence.Variables != null)
                        {
                            int sequenceElementsCount = 0;
                            foreach (var userVar in userSequence.Variables)
                            {
                                sequenceElementsCount += CountElements(userVar.VariableValue, "Unknown", 0);
                            }
                            mistakes += sequenceElementsCount;
                            _logger.LogDebug($">>> ADDING {sequenceElementsCount} MISTAKES for extra user step {userSteps[i]}");
                        }
                    }
                }
            }

            // РџСЂРёРѕСЂРёС‚РµС‚ 4: РЅРµРїСЂР°РІРёР»СЊРЅС‹Р№ РЅРѕРјРµСЂ С€Р°РіР° (РѕС‚РґРµР»СЊРЅР°СЏ РїСЂРѕРІРµСЂРєР° РЅР° РєР°Р¶РґРѕРј С€Р°РіРµ)
            // РџСЂРѕРІРµСЂРєР° С‚РѕР»СЊРєРѕ РµСЃР»Рё РїРѕСЃР»РµРґРѕРІР°С‚РµР»СЊРЅРѕСЃС‚СЊ РїСЂР°РІРёР»СЊРЅР°СЏ Рё РєРѕР»РёС‡РµСЃС‚РІРѕ С€Р°РіРѕРІ СЃРѕРІРїР°РґР°РµС‚
            if (!sequenceError && userSteps.Count == programSteps.Count)
            {
                for (int i = 0; i < userSteps.Count; i++)
                {
                    bool stepMismatch = false;

                    // РџСЂРѕРІРµСЂСЏРµРј, РµСЃС‚СЊ Р»Рё РїРѕР»СЊР·РѕРІР°С‚РµР»СЊСЃРєРёР№ С€Р°Рі РІ РїСЂРѕРіСЂР°РјРјРµ РЅР° РїСЂР°РІРёР»СЊРЅРѕР№ РїРѕР·РёС†РёРё
                    if (i < programSteps.Count && userSteps[i] != programSteps[i])
                    {
                        stepMismatch = true;
                    }
                    // РџСЂРѕРІРµСЂСЏРµРј, РµСЃС‚СЊ Р»Рё РїРѕР»СЊР·РѕРІР°С‚РµР»СЊСЃРєРёР№ С€Р°Рі РІ РїСЂРѕРіСЂР°РјРјРµ РІРѕРѕР±С‰Рµ
                    else if (i >= programSteps.Count || !programSteps.Contains(userSteps[i]))
                    {
                        stepMismatch = true;
                    }

                    if (stepMismatch)
                    {
                        // Partial credit: считаем ошибки только текущего шага i, а не всех последующих
                        var programSequence = trueProgramSequences.FirstOrDefault(ps => ps.Sequence == programSteps[i]);
                        if (programSequence != null)
                        {
                            int sequenceElementsCount = 0;
                            foreach (var programVar in programSequence.Variables)
                            {
                                sequenceElementsCount += CountElements(programVar.Value, programVar.Type, programVar.Rank);
                            }
                            mistakes += sequenceElementsCount;
                            _logger.LogDebug($">>> ADDING {sequenceElementsCount} MISTAKES for wrong step number at program step {programSteps[i]}");
                        }
                        break; // Выходим после первого несоответствия
                    }
                }
            }

            // РџСЂРѕРІРµСЂСЏРµРј С€Р°РіРё Рё РїРµСЂРµРјРµРЅРЅС‹Рµ, СЃРѕР±РёСЂР°СЏ РІСЃРµ РѕС€РёР±РєРё
            foreach (var (sequence, variables) in validSequences)
            {
                var userStep = variables.First().Step;
                bool isCorrect = true;
                float correctElementsInSequence = 0f;
                float totalElementsInSequence = 0f;

                // РџСЂРѕРІРµСЂРєР° СЃРѕРѕС‚РІРµС‚СЃС‚РІРёСЏ С€Р°РіР°
                var trueProgramSequence = trueProgramSequences.FirstOrDefault(tps => tps.Sequence == sequence);
                if (trueProgramSequence == null)
                {
                    isCorrect = false;
                    // РЎС‡РёС‚Р°РµРј РІСЃРµ СЌР»РµРјРµРЅС‚С‹ РїРѕР»СЊР·РѕРІР°С‚РµР»СЊСЃРєРёС… РїРµСЂРµРјРµРЅРЅС‹С… РєР°Рє РѕС€РёР±РєРё
                    int stepElementsCount = 0;
                    foreach (var userVar in variables)
                    {
                        int elementCount = CountElements(userVar.VariableValue, "Unknown", 0);
                        stepElementsCount += elementCount;
                    }
                    mistakes += stepElementsCount;
                    _logger.LogDebug($">>> ADDING {stepElementsCount} MISTAKES for missing step {userStep} at sequence {sequence}");

                    if (request.Type == 0)
                    {
                        response.Errors.Add(new ErrorDto
                        {
                            TestId = testId,
                            Sequence = sequence,
                            Step = userStep,
                            Message = $"User step {userStep} at sequence {sequence} does not exist in program execution"
                        });
                    }
                    _logger.LogDebug($"Step mismatch at sequence={sequence}: user step={userStep} not found in true program steps");
                }
                else
                {
                    // РџСЂРѕРІРµСЂРєР° РїРµСЂРµРјРµРЅРЅС‹С… РґР»СЏ СЃРѕРѕС‚РІРµС‚СЃС‚РІРёСЏ С€Р°РіР°
                    bool stepMismatch = false;
                    foreach (var userVar in variables)
                    {
                        var trueVar = trueProgramSequence.Variables.FirstOrDefault(tv =>
                            String.Equals(tv.VariableName, userVar.VariableName, StringComparison.OrdinalIgnoreCase));
                        if (trueVar == null)
                        {
                            stepMismatch = true;
                            break;
                        }
                    }
                    if (stepMismatch)
                    {
                        isCorrect = false;
                        // РЎС‡РёС‚Р°РµРј РІСЃРµ СЌР»РµРјРµРЅС‚С‹ РїРµСЂРµРјРµРЅРЅС‹С… РєР°Рє РѕС€РёР±РєРё РїСЂРё РЅРµСЃРѕРѕС‚РІРµС‚СЃС‚РІРёРё РїРµСЂРµРјРµРЅРЅС‹С…
                        int stepElementsCount = 0;
                        foreach (var userVar in variables)
                        {
                            int elementCount = CountElements(userVar.VariableValue, "Unknown", 0);
                            stepElementsCount += elementCount;
                        }
                        mistakes += stepElementsCount;
                        _logger.LogDebug($">>> ADDING {stepElementsCount} MISTAKES for step variable mismatch at sequence {sequence}");

                        if (request.Type == 0)
                        {
                            response.Errors.Add(new ErrorDto
                            {
                                TestId = testId,
                                Sequence = sequence,
                                Step = userStep,
                                Message = $"User step {userStep} at sequence {sequence} contains variables not matching true program step"
                            });
                        }
                        _logger.LogDebug($"Step mismatch at sequence={sequence}: user step={userStep} variables do not match true program step");
                    }
                }

                // РџСЂРѕРІРµСЂРєР° Р·РЅР°С‡РµРЅРёР№ РїРµСЂРµРјРµРЅРЅС‹С…
                foreach (var userVar in variables.OrderBy(v => v.VariableName))
                {
                    var substituteVar = substituteResult.Values.FirstOrDefault(sv =>
                        sv.Step == sequence &&
                        String.Equals(sv.VariableName, userVar.VariableName, StringComparison.OrdinalIgnoreCase));

                    int elementCount = CountElements(userVar.VariableValue, substituteVar?.Type ?? "Unknown", substituteVar?.Rank ?? 0);
                    userAllVariablesCount += elementCount;
                    totalElementsInSequence += elementCount;

                    if (substituteVar == null)
                    {
                        isCorrect = false;
                        mistakes += elementCount; // РЎС‡РёС‚Р°РµРј РІСЃРµ СЌР»РµРјРµРЅС‚С‹ РїРµСЂРµРјРµРЅРЅРѕР№ РєР°Рє РѕС€РёР±РєРё
                        _logger.LogDebug($">>> ADDING {elementCount} MISTAKES for missing substitute value for {userVar.VariableName}");

                        if (request.Type == 0)
                        {
                            response.Errors.Add(new ErrorDto
                            {
                                TestId = testId,
                                Sequence = sequence,
                                Step = userStep,
                                VariableName = userVar.VariableName,
                                Message = $"No matching value in substitute-values for {userVar.VariableName} at sequence={sequence}"
                            });
                        }
                        _logger.LogDebug($"No matching value for sequence={sequence}, variable={userVar.VariableName}, elements={elementCount}");
                        continue;
                    }

                    var userValue = userVar.VariableValue?.Trim();
                    var substituteValue = substituteVar.Value?.Trim();
                    var userBytes = userValue != null ? BitConverter.ToString(Encoding.UTF8.GetBytes(userValue)).Replace("-", "") : "null";
                    var substituteBytes = substituteValue != null ? BitConverter.ToString(Encoding.UTF8.GetBytes(substituteValue)).Replace("-", "") : "null";

                    _logger.LogDebug($"Comparing: sequence={sequence}, algoStep={userStep}, userVar={userVar.VariableName}, userValue={userValue}, userBytes={userBytes}, substituteVar={substituteVar.VariableName}, substituteValue={substituteValue}, substituteBytes={substituteBytes}, substituteStep={substituteVar.Step}");

                    var (matches, total) = CompareValues(userValue, substituteValue, substituteVar.Type, substituteVar.Rank);
                    correctElementsInSequence += matches;
                    totalElementsInSequence += total;

                    if (matches < total)
                    {
                        isCorrect = false;
                        int elementMistakes = (int)(total - matches);
                        mistakes += elementMistakes;
                        
                        // Partial credit: подставить user_value в эталон для последующих шагов
                        substitutionMap[(sequence, userVar.VariableName)] = userValue;
                        
                        _logger.LogDebug($">>> ADDING {elementMistakes} MISTAKES for variable {userVar.VariableName} (matches: {matches}, total: {total})");
                        
                        // Serilog: логирование mismatch для partial credit
                        Log.Warning("MISMATCH: testId={TestId}, sequence={Sequence}, variable={VarName}, " +
                                   "expected={Expected}, actual={Actual}, matches={Matches}/{Total}",
                                   testId, sequence, userVar.VariableName, substituteValue, userValue, matches, total);

                        if (request.Type == 0)
                        {
                            response.Errors.Add(new ErrorDto
                            {
                                TestId = testId,
                                Sequence = sequence,
                                Step = userStep,
                                VariableName = userVar.VariableName,
                                Message = $"Incorrect value for {userVar.VariableName}: expected {substituteValue}, got {userValue}, mismatches={elementMistakes}"
                            });
                        }
                        _logger.LogDebug($"Mismatch: sequence={sequence}, algoStep={userStep}, userVar={userVar.VariableName}, expected={substituteValue}, got={userValue}, userBytes={userBytes}, substituteBytes={substituteBytes}, mismatches={elementMistakes}");
                    }
                    else
                    {
                        _logger.LogDebug($"Match: sequence={sequence}, algoStep={userStep}, userVar={userVar.VariableName}, value={userValue}, bytes={userBytes}, elements={total}");
                    }
                }

                // РџСЂРѕРІРµСЂРєР° algoVariables
                // Обновляем эталонные значения с подстановками для следующего шага
                if (substitutionMap.Any())
                {
                    try
                    {
                        var updatedReferenceValues = await _referenceValueService
                            .ComputeReferenceValuesWithSubstitutionAsync(testId, substitutionMap);
                        
                        // Преобразуем обновлённые значения в SubstitutedVariableValue
                        var updatedProgramValues = updatedReferenceValues.Select(rv => new SubstitutedVariableValue
                        {
                            Step = rv.Step,
                            TrackerHitId = rv.TrackerHitId,
                            VariableName = rv.VarName,
                            Type = rv.VarType,
                            Rank = rv.Rank,
                            Value = rv.Value
                        }).ToList();
                        
                        trueSubstituteResult = new SubstituteValueResult
                        {
                            IsSuccessful = true,
                            Values = updatedProgramValues,
                            Mismatches = new List<Mismatch>(),
                            ProgramSteps = updatedProgramValues.Select(v => v.Step).Distinct().OrderBy(s => s).ToList()
                        };
                        
                        // Обновляем trueProgramSequences
                        trueProgramSequences = trueSubstituteResult.Values
                            .GroupBy(sv => sv.Step)
                            .Select(g => new { Sequence = g.Key, Variables = g.ToList() })
                            .OrderBy(g => g.Sequence)
                            .ToList();
                        
                        _logger.LogDebug("Updated reference values with substitutions for testId={TestId}, substitutionCount={Count}", testId, substitutionMap.Count);
                        
                        // Очищаем словарь подстановок для следующего шага
                        substitutionMap.Clear();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to update reference values with substitutions for testId={TestId}", testId);
                    }
                }

                var expectedAlgoVar = algoVariables.FirstOrDefault(av => av.Step == userStep && av.LineNumber == substituteResult.Values.FirstOrDefault(sv => sv.Step == sequence && sv.VariableName == variables.First().VariableName)?.TrackerHitId);
                if (expectedAlgoVar == null)
                {
                    isCorrect = false;
                    // Р”Р»СЏ РЅРµРІРµСЂРЅРѕРіРѕ РЅРѕРјРµСЂР° С€Р°РіР° РґРѕР±Р°РІР»СЏРµРј 1 РѕС€РёР±РєСѓ
                    mistakes += 1;
                    _logger.LogDebug($">>> ADDING 1 MISTAKE for wrong AlgoStep at sequence {sequence}, step {userStep}");

                    if (request.Type == 0)
                    {
                        response.Errors.Add(new ErrorDto
                        {
                            TestId = testId,
                            Sequence = sequence,
                            Step = userStep,
                            Message = $"РќРµРІРµСЂРЅС‹Р№ РЅРѕРјРµСЂ С€Р°РіР°: РЅРµС‚ Р·Р°РїРёСЃРё РІ algoVariables РґР»СЏ step={userStep} Рё sequence={sequence}"
                        });
                    }
                    _logger.LogDebug($"Wrong AlgoStep detected at sequence={sequence}: no matching algoVariable for step={userStep}");
                }

                stepResults.Add(new StepResultDto
                {
                    AlgoStep = userStep,
                    IsCorrect = isCorrect
                });

                // РќР°С…РѕРґРёРј РёР»Рё СЃРѕР·РґР°РµРј Р·Р°РїРёСЃСЊ РґР»СЏ РґР°РЅРЅРѕРіРѕ С€Р°РіР°
                var existingStepResponse = testStepResponses.FirstOrDefault(tsr =>
                    tsr.TestId == testId && tsr.AlgoId == testData.AlgoId && tsr.AlgoStep == userStep);

                if (existingStepResponse == null)
                {
                    testStepResponses.Add(new TestStepResponse
                    {
                        TestId = testId,
                        AlgoId = testData.AlgoId,
                        AlgoStep = userStep,
                        CorrectCount = isCorrect ? 1 : 0,
                        IncorrectCount = isCorrect ? 0 : 1
                    });
                }
                else
                {
                    existingStepResponse.CorrectCount += isCorrect ? 1 : 0;
                    existingStepResponse.IncorrectCount += isCorrect ? 0 : 1;
                }

                _logger.LogDebug($"Sequence={sequence}, algoStep={userStep}, isCorrect={isCorrect}, correctElements={correctElementsInSequence}, totalElements={totalElementsInSequence}");
            }

            if (userMaxSequence > programMaxStep)
            {
                for (int sequence = programMaxStep + 1; sequence <= userMaxSequence; sequence++)
                {
                    var userSequence = validSequences.FirstOrDefault(s => s.Sequence == sequence);
                    if (userSequence.Variables != null)
                    {
                        var step = userSequence.Variables.First().Step;
                        if (request.Type == 0)
                        {
                            response.Errors.Add(new ErrorDto
                            {
                                TestId = testId,
                                Sequence = sequence,
                                Step = step,
                                Message = $"РџРѕР»СЊР·РѕРІР°С‚РµР»СЊ РёРјРµРµС‚ Р»РёС€РЅРёР№ С€Р°Рі sequence={sequence}"
                            });
                        }
                        // Р”Р»СЏ Р»РёС€РЅРµРіРѕ С€Р°РіР° СЃС‡РёС‚Р°РµРј РІСЃРµ СЌР»РµРјРµРЅС‚С‹ РїРµСЂРµРјРµРЅРЅС‹С… РєР°Рє РѕС€РёР±РєРё
                        int stepElementsCount = 0;
                        foreach (var userVar in userSequence.Variables)
                        {
                            int elementCount = CountElements(userVar.VariableValue, "Unknown", 0);
                            stepElementsCount += elementCount;
                        }
                        mistakes += stepElementsCount;
                        _logger.LogDebug($">>> ADDING {stepElementsCount} MISTAKES for excess step at sequence {sequence}");
                        _logger.LogDebug($"User has excess step at sequence={sequence}");
                    }
                }
            }

            if (programMaxStep > userMaxSequence)
            {
                for (int step = userMaxSequence + 1; step <= programMaxStep; step++)
                {
                    var programVars = trueSubstituteResult.Values.Where(sv => sv.Step == step).ToList();
                    float totalElementsInSequence = 0f;

                    foreach (var programVar in programVars)
                    {
                        int elementCount = CountElements(programVar.Value, programVar.Type, programVar.Rank);
                        totalElementsInSequence += elementCount;
                        mistakes += elementCount;
                        _logger.LogDebug($">>> ADDING {elementCount} MISTAKES for missing sequence {step}, variable {programVar.VariableName}");
                        _logger.LogDebug($"Missing sequence={step}, variable={programVar.VariableName}, elements={elementCount}");
                    }

                    stepResults.Add(new StepResultDto
                    {
                        AlgoStep = step,
                        IsCorrect = false
                    });

                    testStepResponses.Add(new TestStepResponse
                    {
                        TestId = testId,
                        AlgoId = testData.AlgoId,
                        AlgoStep = step,
                        CorrectCount = 0,
                        IncorrectCount = 1
                    });

                    if (request.Type == 0)
                    {
                        response.Errors.Add(new ErrorDto
                        {
                            TestId = testId,
                            Sequence = step,
                            Message = $"РџРѕР»СЊР·РѕРІР°С‚РµР»СЊ РїСЂРѕРїСѓСЃС‚РёР» С€Р°Рі sequence={step}"
                        });
                    }
                    _logger.LogDebug($"Missing sequence={step}, algoStep=0, isCorrect=false, totalElements={totalElementsInSequence}");
                }
            }

            float testScore = 0f;
            int userStepsCount = validSequences.Count;
            int programStepsCount = programMaxStep;
            if (userStepsCount > 0 && programStepsCount > 0 && userAllVariablesCount > 0)
            {
                float rawScore = 100f * (1f - (float)mistakes / userAllVariablesCount) *
                                 ((float)programStepsCount / userStepsCount);
                testScore = Math.Max(0f, Math.Min(100f, rawScore));
                testScores.Add(testScore);

                // Detailed logging for debugging
                _logger.LogDebug($"=== SCORE CALCULATION FOR TEST {testId} ===");
                _logger.LogDebug($"Mistakes: {mistakes}");
                _logger.LogDebug($"User all variables count: {userAllVariablesCount}");
                _logger.LogDebug($"User steps count: {userStepsCount}");
                _logger.LogDebug($"Program steps count: {programStepsCount}");
                _logger.LogDebug($"Error rate: {(float)mistakes / userAllVariablesCount:F4}");
                _logger.LogDebug($"Accuracy: {1f - (float)mistakes / userAllVariablesCount:F4}");
                _logger.LogDebug($"Step ratio: {(float)programStepsCount / userStepsCount:F4}");
                _logger.LogDebug($"Raw score: {rawScore:F2}");
                _logger.LogDebug($"Final score: {testScore:F2}");
                _logger.LogDebug($"=== END SCORE CALCULATION ===");
            }
            else
            {
                // Insufficient data for calculation: userStepsCount=0 || programStepsCount=0 || userAllVariablesCount=0
                _logger.LogDebug($"Score calculation skipped for testId={testId}: userStepsCount={userStepsCount}, programStepsCount={programStepsCount}, userAllVariablesCount={userAllVariablesCount}, assigning score=0");
                testScores.Add(0f);
            }

            if (request.Type == 1)
            {
                float correctTotal = testStepResponses.Sum(r => r.CorrectCount);
                float incorrectTotal = testStepResponses.Sum(r => r.IncorrectCount);
                float ability = 0f;
                if (correctTotal > 0)
                {
                    ability = incorrectTotal == 0
                        ? (float)Math.Log(correctTotal)
                        : (float)Math.Log(correctTotal / incorrectTotal);
                    ability = Math.Min(Math.Max(0f, ability), 0.95f);
                }
                _logger.LogDebug($"Calculated ability for testId={testId}: correct={correctTotal}, incorrect={incorrectTotal}, ability={ability}");

                var userTestAbility = await _context.UserTestAbilities
                    .FirstOrDefaultAsync(uta => uta.UserId == userId && uta.TestId == testId);

                if (userTestAbility == null)
                {
                    userTestAbility = new UserTestAbility
                    {
                        UserId = userId,
                        TestId = testId,
                        Ability = ability
                    };
                    _context.UserTestAbilities.Add(userTestAbility);
                    _logger.LogDebug($"Added new ability: userId={userId}, testId={testId}, ability={ability}");
                }
                else
                {
                    userTestAbility.Ability = (userTestAbility.Ability + ability) / 2f;
                    userTestAbility.Ability = Math.Min(userTestAbility.Ability, 0.95f);
                    _context.UserTestAbilities.Update(userTestAbility);
                    _logger.LogDebug($"Updated ability: userId={userId}, testId={testId}, newAbility={userTestAbility.Ability}");
                }
            }

            // Handle user and program solutions using execution strategy (Npgsql compatible)
            try
            {
                await _context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    using var transaction = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        // Delete existing user solutions
                        var existingUserSolution = await _context.SolutionsByUsers
                            .Where(s => s.SessionId == sessionId && s.UserId == userId && s.TestId == testId)
                            .ToListAsync();
                        if (existingUserSolution.Any())
                        {
                            _logger.LogDebug($"Removing existing user solution for sessionId={sessionId}, userId={userId}, testId={testId}");
                            var existingUserVariables = await _context.VariablesSolutionsByUsers
                                .Where(v => v.TestId == testId && v.SessionId == sessionId && existingUserSolution.Select(s => s.OrderNumber).Contains(v.OrderNumber))
                                .ToListAsync();
                            _context.VariablesSolutionsByUsers.RemoveRange(existingUserVariables);
                            _context.SolutionsByUsers.RemoveRange(existingUserSolution);
                            await _context.SaveChangesAsync();
                            _logger.LogDebug($"Removed {existingUserSolution.Count()} user solutions and {existingUserVariables.Count()} variables");
                        }

                        // Add new user solutions
                        foreach (var (sequence, variables) in validSequences)
                        {
                            var step = variables.First().Step;
                            var stepDifficulty = stepDifficulties.GetValueOrDefault(step, 0.5f);
                            var userStep = new SolutionsByUser
                            {
                                SessionId = sessionId,
                                UserId = userId,
                                TestId = testId,
                                UserStep = step,
                                UserLineNumber = 1,
                                OrderNumber = sequence,
                                StepDifficult = stepDifficulty
                            };
                            _context.SolutionsByUsers.Add(userStep);
                            var variableGroups = variables.GroupBy(v => v.VariableName).ToList();

                            foreach (var variableGroup in variableGroups)
                            {
                                var variable = variableGroup.Last();
                                var userVariable = new VariablesSolutionsByUser
                                {
                                    SessionId = sessionId,
                                    UserId = userId,
                                    UserStep = step,
                                    UserLineNumber = 1,
                                    OrderNumber = sequence,
                                    TestId = testId,
                                    VarName = variable.VariableName,
                                    VarValue = variable.VariableValue
                                };
                                _context.VariablesSolutionsByUsers.Add(userVariable);
                            }
                        }

                        // Check for duplicate variables in trueProgramSequences
                        var duplicateProgramVariables = trueProgramSequences
                            .SelectMany(s => s.Variables, (s, v) => new { s.Sequence, v.VariableName })
                            .GroupBy(x => new { x.Sequence, x.VariableName })
                            .Where(g => g.Count() > 1)
                            .ToList();

                        if (duplicateProgramVariables.Any())
                        {
                            var errorMessage = $"Duplicate variables detected in trueProgramSequences for testId={testId}: {JsonSerializer.Serialize(duplicateProgramVariables)}";
                            _logger.LogError(errorMessage);
                            response.Errors.Add(new ErrorDto { TestId = testId, Message = errorMessage });
                            await transaction.RollbackAsync();
                            return;
                        }

                        // Delete existing program solutions
                        var existingProgramSolution = await _context.SolutionsByPrograms
                            .Where(s => s.SessionId == sessionId && s.TestId == testId)
                            .ToListAsync();
                        if (existingProgramSolution.Any())
                        {
                            _logger.LogDebug($"Removing existing program solution for sessionId={sessionId}, testId={testId}");
                            var existingProgramVariables = await _context.VariablesSolutionsByPrograms
                                .Where(v => v.TestId == testId && v.SessionId == sessionId && existingProgramSolution.Select(s => s.OrderNumber).Contains(v.OrderNumber))
                                .ToListAsync();
                            _context.VariablesSolutionsByPrograms.RemoveRange(existingProgramVariables);
                            _context.SolutionsByPrograms.RemoveRange(existingProgramSolution);
                            await _context.SaveChangesAsync();
                            _logger.LogDebug($"Removed {existingProgramSolution.Count()} program solutions and {existingProgramVariables.Count()} variables");
                        }

                        // Add new program solutions
                        foreach (var sequence in trueProgramSequences)
                        {
                            var step = sequence.Sequence;
                            var stepDifficulty = stepDifficulties.GetValueOrDefault(step, 0.5f);
                            var programStep = new SolutionsByProgram
                            {
                                SessionId = sessionId,
                                TestId = testId,
                                ProgramStep = step,
                                ProgramLineNumber = 1,
                                OrderNumber = step,
                                StepDifficult = stepDifficulty
                            };
                            _context.SolutionsByPrograms.Add(programStep);

                            var variableGroups = sequence.Variables.GroupBy(v => v.VariableName).ToList();
                            foreach (var variableGroup in variableGroups)
                            {
                                var variable = variableGroup.Last();
                                var programVariable = new VariablesSolutionsByProgram
                                {
                                    SessionId = sessionId,
                                    ProgramStep = step,
                                    ProgramLineNumber = 1,
                                    OrderNumber = step,
                                    TestId = testId,
                                    VarName = variable.VariableName,
                                    VarValue = variable.Value
                                };
                                _context.VariablesSolutionsByPrograms.Add(programVariable);
                            }
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        _logger.LogDebug($"Saved solutions for testId={testId}, userId={userId}, sessionId={sessionId}");
                    }
                    catch (Exception)
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Exception in saving solutions: {ex.Message}, InnerException: {ex.InnerException?.Message}");
                response.Errors.Add(new ErrorDto
                {
                    TestId = testId,
                    Message = $"Failed to save solutions: {ex.Message}, InnerException: {ex.InnerException?.Message}"
                });
                continue; // Continue to the next test to avoid breaking the entire loop
            }


            var updateStepResponse = new UpdateStepResponseDto
            {
                TestId = testId,
                AlgoId = testData.AlgoId,
                StepResults = stepResults
            };

            if (request.Type == 1)
            {
                // Direct DB operation for step responses (replaces HTTP PUT to TestManagement)
                var existingStepResponses = await _context.TestStepResponses
                    .Where(tsr => tsr.TestId == testId)
                    .ToListAsync();
                _context.TestStepResponses.RemoveRange(existingStepResponses);

                foreach (var tsr in testStepResponses)
                {
                    _context.TestStepResponses.Add(new TestStepResponse
                    {
                        TestId = tsr.TestId,
                        AlgoId = tsr.AlgoId,
                        AlgoStep = tsr.AlgoStep,
                        CorrectCount = tsr.CorrectCount,
                        IncorrectCount = tsr.IncorrectCount
                    });
                }
                await _context.SaveChangesAsync();
                _logger.LogDebug($"Saved step responses for testId={testId}: {testStepResponses.Count} entries");

                qualityUpdates.Add(updateStepResponse);
            }
            else
            {
                _logger.LogDebug($"Training session (Type=0), skipping modify-step-responses for testId={testId}");
            }
        }

        // РџРѕСЃР»Рµ С†РёРєР»Р° РїРѕ С‚РµСЃС‚Р°Рј вЂ” СЃРѕС…СЂР°РЅРµРЅРёРµ РѕР±С‰РёС… СЂРµР·СѓР»СЊС‚Р°С‚РѕРІ
        if (testScores.Any())
        {
            float averageScore = testScores.Average();
            response.Score = averageScore;
            _logger.LogDebug($"Average score for sessionId={request.SessionId}: {averageScore}");

            var existingGrade = await _context.Grades
                .FirstOrDefaultAsync(g => g.UserId == request.UserId && g.SessionId == request.SessionId);

            if (existingGrade == null)
            {
                var newGrade = new Grade
                {
                    UserId = request.UserId,
                    SessionId = request.SessionId,
                    Mark = averageScore,
                    Datetime = DateTime.UtcNow
                };
                _context.Grades.Add(newGrade);
                _logger.LogDebug($"Added new grade: userId={request.UserId}, sessionId={request.SessionId}, mark={averageScore}");
            }
            else if (request.Type == 1)
            {
                existingGrade.Mark = averageScore;
                existingGrade.Datetime = DateTime.UtcNow;
                _context.Grades.Update(existingGrade);
                _logger.LogDebug($"Updated grade: userId={request.UserId}, sessionId={request.SessionId}, mark={averageScore}");
            }
            else
            {
                _logger.LogDebug($"Training session (Type=0), grade not updated: userId={request.UserId}, sessionId={request.SessionId}, existing mark={existingGrade.Mark}");
            }

            await _context.SaveChangesAsync();
        }

        if (request.Type == 1 && qualityUpdates.Any())
        {
            foreach (var update in qualityUpdates)
            {
                await UpdateQualityParametersAsync(update.TestId, update.AlgoId, update.StepResults);
            }
            _logger.LogDebug($"Updated quality parameters for {qualityUpdates.Count} tests");
        }
        else if (request.Type == 1 && !qualityUpdates.Any())
        {
            _logger.LogDebug($"No quality updates to process for sessionId={request.SessionId}");
        }

        if (!hasProcessedTests && request.Type == 0 && response.Errors.Any())
        {
            _logger.LogError("No valid tests processed, returning errors.");
        }

        _logger.LogInformation($"Successfully uploaded evaluation data for userId={request.UserId}, sessionId={request.SessionId}");
        return response;
    }

    internal int CountElements(string? value, string type, int rank)
    {
        // РЎРєР°Р»СЏСЂРЅС‹Рµ С‚РёРїС‹ вЂ” РІСЃРµРіРґР° 1 СЌР»РµРјРµРЅС‚
        if (rank == 0 || !type.Contains("[]"))
            return 1;

        // РџСѓСЃС‚РѕРµ Р·РЅР°С‡РµРЅРёРµ РґР»СЏ РјР°СЃСЃРёРІР° вЂ” СЃС‡РёС‚Р°РµРј РєР°Рє 1 СЌР»РµРјРµРЅС‚ (РјРёРЅРёРјР°Р»СЊРЅР°СЏ РѕС€РёР±РєР°)
        if (string.IsNullOrEmpty(value))
            return 1;

        // РћРґРЅРѕРјРµСЂРЅС‹Р№ РјР°СЃСЃРёРІ
        if (rank == 1 && type.Contains("[]"))
            return value.Split(',', StringSplitOptions.None).Length;

        // Р”РІСѓРјРµСЂРЅС‹Р№ РјР°СЃСЃРёРІ
        if (rank == 2 && type.Contains("[]"))
        {
            var rows = value.Split(';', StringSplitOptions.None);
            return rows.Sum(row => row.Split(',', StringSplitOptions.None).Length);
        }

        return 1;
    }

    internal (float matches, float total) CompareValues(string? userValue, string? substituteValue, string type, int rank)
    {
        // 1. РћР±Р° null/РїСѓСЃС‚С‹Рµ
        if (string.IsNullOrEmpty(userValue) && string.IsNullOrEmpty(substituteValue))
            return (1f, 1f);
        if (string.IsNullOrEmpty(userValue) || string.IsNullOrEmpty(substituteValue))
            return (0f, 1f);

        // 2. РЎРєР°Р»СЏСЂРЅС‹Рµ С‚РёРїС‹
        if (rank == 0 || !type.Contains("[]"))
        {
            // РџСЂРѕР±СѓРµРј С‡РёСЃР»РѕРІРѕРµ СЃСЂР°РІРЅРµРЅРёРµ (InvariantCulture РґР»СЏ РїРѕРґРґРµСЂР¶РєРё "5.0" РІ Р»СЋР±РѕР№ Р»РѕРєР°Р»Рё)
            if (float.TryParse(userValue.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float userNum) &&
                float.TryParse(substituteValue.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float subNum))
            {
                return Math.Abs(userNum - subNum) < 1e-6 ? (1f, 1f) : (0f, 1f);
            }
            // Fallback: СЃС‚СЂРѕРєРѕРІРѕРµ СЃСЂР°РІРЅРµРЅРёРµ СЃ Trim
            return String.Equals(userValue.Trim(), substituteValue.Trim(), StringComparison.Ordinal)
                ? (1f, 1f) : (0f, 1f);
        }

        // 3. РњР°СЃСЃРёРІС‹ 1D
        if (rank == 1 && type.Contains("[]"))
        {
            var userElements = userValue.Split(',', StringSplitOptions.TrimEntries);
            var substituteElements = substituteValue.Split(',', StringSplitOptions.TrimEntries);
            float total = Math.Max(userElements.Length, substituteElements.Length);
            float matches = 0f;

            for (int i = 0; i < Math.Min(userElements.Length, substituteElements.Length); i++)
            {
                if (TryNumericEquals(userElements[i].Trim(), substituteElements[i].Trim()))
                    matches++;
                else
                    _logger.LogDebug($"Mismatch in array element at index {i}: expected {substituteElements[i]}, got {userElements[i]}");
            }
            return (matches, total);
        }

        // 4. РњР°СЃСЃРёРІС‹ 2D
        if (rank == 2 && type.Contains("[]"))
        {
            var userRows = userValue.Split(';', StringSplitOptions.TrimEntries);
            var substituteRows = substituteValue.Split(';', StringSplitOptions.TrimEntries);
            float matches = 0f;
            float total = 0f;

            for (int i = 0; i < Math.Min(userRows.Length, substituteRows.Length); i++)
            {
                var userElements = userRows[i].Split(',', StringSplitOptions.TrimEntries);
                var substituteElements = substituteRows[i].Split(',', StringSplitOptions.TrimEntries);
                total += Math.Max(userElements.Length, substituteElements.Length);

                for (int j = 0; j < Math.Min(userElements.Length, substituteElements.Length); j++)
                {
                    if (TryNumericEquals(userElements[j].Trim(), substituteElements[j].Trim()))
                        matches++;
                    else
                        _logger.LogDebug($"Mismatch in 2D array element at [{i},{j}]: expected {substituteElements[j]}, got {userElements[j]}");
                }
            }

            if (userRows.Length != substituteRows.Length)
            {
                for (int i = Math.Min(userRows.Length, substituteRows.Length);
                     i < Math.Max(userRows.Length, substituteRows.Length); i++)
                {
                    var elements = (i < userRows.Length ? userRows[i] : substituteRows[i])
                        .Split(',', StringSplitOptions.TrimEntries);
                    total += elements.Length;
                }
            }

            return (matches, total);
        }

        // Fallback
        float fallbackTotal = 1f;
        float fallbackMatches = String.Equals(userValue.Trim(), substituteValue.Trim(), StringComparison.Ordinal)
            ? 1f : 0f;
        return (fallbackMatches, fallbackTotal);
    }

    /// <summary>
    /// РЎСЂР°РІРЅРёРІР°РµС‚ РґРІР° Р·РЅР°С‡РµРЅРёСЏ: СЃРЅР°С‡Р°Р»Р° РєР°Рє С‡РёСЃР»Р°, РµСЃР»Рё РЅРµ СѓРґР°Р»РѕСЃСЊ вЂ” РєР°Рє СЃС‚СЂРѕРєРё.
    /// </summary>
    private bool TryNumericEquals(string a, string b)
    {
        if (float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float numA) &&
            float.TryParse(b, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float numB))
            return Math.Abs(numA - numB) < 1e-6;
        return String.Equals(a, b, StringComparison.Ordinal);
    }

    private async Task UpdateQualityParametersAsync(int testId, int algoId, List<StepResultDto> stepResults)
    {
        try
        {
            var test = await _context.Tests.FirstOrDefaultAsync(t => t.TestId == testId);
            if (test == null)
            {
                _logger.LogError($"Test not found for quality update: testId={testId}");
                return;
            }

            var algoSteps = await _context.AlgorithmSteps
                .Where(a => a.AlgoId == algoId)
                .ToListAsync();

            var existingStepResponses = await _context.TestStepResponses
                .Where(tsr => tsr.TestId == testId)
                .ToListAsync();

            foreach (var stepResult in stepResults)
            {
                var stepResponse = existingStepResponses.FirstOrDefault(s => s.AlgoStep == stepResult.AlgoStep);
                if (stepResponse == null)
                {
                    stepResponse = new TestStepResponse
                    {
                        TestId = testId,
                        AlgoId = algoId,
                        AlgoStep = stepResult.AlgoStep,
                        CorrectCount = stepResult.IsCorrect ? 1 : 0,
                        IncorrectCount = stepResult.IsCorrect ? 0 : 1
                    };
                    _context.TestStepResponses.Add(stepResponse);
                }
                else
                {
                    stepResponse.CorrectCount += stepResult.IsCorrect ? 1 : 0;
                    stepResponse.IncorrectCount += stepResult.IsCorrect ? 0 : 1;
                }

                float stepDifficulty = 0f;
                if (stepResponse.CorrectCount > 0)
                {
                    stepDifficulty = stepResponse.IncorrectCount == 0
                        ? (float)Math.Log(Math.Max(1, stepResponse.CorrectCount))
                        : (float)Math.Max(Math.Log((float)(stepResponse.CorrectCount / stepResponse.IncorrectCount)), 0);
                }
                float normalizedStepDifficulty = (float)Math.Log10(stepDifficulty + 1) / 10f;
                normalizedStepDifficulty = Math.Min(Math.Max(normalizedStepDifficulty, 0f), 1f);

                var algoStep = algoSteps.FirstOrDefault(a => a.AlgoStep == stepResult.AlgoStep);
                if (algoStep != null)
                {
                    algoStep.Difficult = normalizedStepDifficulty;
                }
            }

            float testDifficulty = algoSteps.Any()
                ? algoSteps.Average(a => a.Difficult)
                : test.Difficult;
            float normalizedTestDifficulty = Math.Min(Math.Max(testDifficulty, 0f), 1f);
            test.Difficult = normalizedTestDifficulty;

            // Update SolvedCount/UnsolvedCount in the same transaction
            int totalCorrect = stepResults.Count(sr => sr.IsCorrect);
            int totalIncorrect = stepResults.Count(sr => !sr.IsCorrect);
            test.SolvedCount += totalCorrect;
            test.UnsolvedCount += totalIncorrect;

            await _context.SaveChangesAsync();
            _logger.LogDebug($"Updated quality parameters for testId={testId}: solvedCount+={totalCorrect}, unsolvedCount+={totalIncorrect}");
        }
        catch (Exception ex)
        {
            _logger.LogError($"Exception in UpdateQualityParametersAsync for testId={testId}: {ex.Message}");
        }
    }
}