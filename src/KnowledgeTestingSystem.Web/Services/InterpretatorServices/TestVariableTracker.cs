using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

public static class TestVariableTracker
{
    private static string _codeId;
    private static string _userDataPath;
    private static readonly HashSet<string> _mismatchKeys = new HashSet<string>();

    public static void Initialize(string codeId, string userDataPath)
    {
        _codeId = codeId;
        _userDataPath = userDataPath;
        _mismatchKeys.Clear();

        var debugPath = Path.Combine(Directory.GetCurrentDirectory(), "code_files", "debug.txt");
        File.AppendAllText(debugPath,
            $"[{DateTime.Now}][TestVariableTracker] Initialized: codeId={codeId}, userDataPath={userDataPath}\n");
    }

    public class ValueData
    {
        public int TrackerHitId { get; set; }
        public int LineNumber { get; set; }
        public string VariableName { get; set; }
        public string Type { get; set; }
        public int Rank { get; set; }
        public string Value { get; set; }
    }

    public class MismatchData
    {
        public int TrackerHitId { get; set; }
        public int LineNumber { get; set; }
        public string VariableName { get; set; }
        public string ExpectedValue { get; set; }
        public string ActualValue { get; set; }
    }

    public static Dictionary<string, object> TrackVariables(int methodId, int lineNumber, params (string Name, object Value)[] variables)
    {
        try
        {
            var valuesLines = new List<string>();
            var mismatchesLines = new List<string>();
            var userValues = new List<(string VariableName, string Value)>();

            // Читаем userdata файл, если он существует и не пуст
            if (File.Exists(_userDataPath) && new FileInfo(_userDataPath).Length > 0)
            {
                var userData = File.ReadAllLines(_userDataPath);
                userValues = userData
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    .Where(parts => parts.Length >= 4 && int.TryParse(parts[0], out int step) && step == methodId && int.TryParse(parts[1], out int trackerId) && trackerId == methodId)
                    .Select(parts => (VariableName: parts[2], Value: parts[3]))
                    .ToList();
            }

            var updatedValues = new Dictionary<string, object>();

            foreach (var (name, value) in variables)
            {
                string stringValue = value switch
                {
                    Array array when array.Rank == 1 => string.Join(",", array.Cast<object>().Select(x => x?.ToString() ?? "null")),
                    Array array when array.Rank == 2 => string.Join(";", Enumerable.Range(0, array.GetLength(0))
                        .Select(i => string.Join(",", Enumerable.Range(0, array.GetLength(1))
                            .Select(j => array.GetValue(i, j)?.ToString() ?? "null")))),
                    _ => value?.ToString() ?? "null"
                };

                string typeName = value?.GetType().Name ?? "null";
                int rank = value is Array arr ? arr.Rank : 0;
                if (rank == 1)
                    typeName = $"{value.GetType().GetElementType().Name}[]";
                else if (rank == 2)
                    typeName = $"{value.GetType().GetElementType().Name}[,]";

                valuesLines.Add($"{methodId}//{lineNumber}//{name}//{typeName}//{rank}//{stringValue}");

                var matchingUserValues = userValues.Where(uv => uv.VariableName == name).ToList();
                foreach (var userValue in matchingUserValues)
                {
                    if (userValue.Value != stringValue)
                    {
                        mismatchesLines.Add($"{methodId}//{lineNumber}//{name}//{stringValue}//{userValue.Value}");
                    }
                    updatedValues[name] = UpdateVariable(value, userValue.Value, value?.GetType());
                }

                if (!matchingUserValues.Any())
                {
                    updatedValues[name] = value;
                }
            }

            var valuesPath = Path.Combine(Directory.GetCurrentDirectory(), "code_files", $"{_codeId}values.txt");
            var mismatchesPath = Path.Combine(Directory.GetCurrentDirectory(), "code_files", $"{_codeId}mismatches.txt");

            if (!File.Exists(valuesPath))
            {
                File.WriteAllText(valuesPath, string.Empty);
            }
            if (!File.Exists(mismatchesPath))
            {
                File.WriteAllText(mismatchesPath, string.Empty);
            }

            File.AppendAllLines(valuesPath, valuesLines);
            File.AppendAllLines(mismatchesPath, mismatchesLines);

            // Выводим в stdout для парсинга ValueSubstitutionService
            Console.WriteLine(string.Join("\n", valuesLines));
            Console.WriteLine(string.Join("\n", mismatchesLines));

            return updatedValues;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object>();
        }
    }

    private static object UpdateVariable(object variable, string userValue, Type variableType)
    {
        if (variableType == null || userValue == null)
            return variable;

        if (variableType == typeof(int))
        {
            if (int.TryParse(userValue, out int value))
                return value;
        }
        else if (variableType == typeof(float))
        {
            if (float.TryParse(userValue.Replace(".", ","), out float value))
                return value;
        }
        else if (variableType == typeof(double))
        {
            if (double.TryParse(userValue.Replace(".", ","), out double value))
                return value;
        }
        else if (variableType == typeof(char))
        {
            if (userValue.StartsWith("'") && userValue.EndsWith("'") && userValue.Length == 3)
                return userValue[1];
        }
        else if (variableType == typeof(string))
        {
            if (userValue.StartsWith("\"") && userValue.EndsWith("\""))
                return userValue.Substring(1, userValue.Length - 2);
        }
        else if (variableType == typeof(int[]))
        {
            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(v => int.Parse(v.Trim()))
                .ToArray();
            return values;
        }
        else if (variableType == typeof(float[]))
        {
            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(v => float.Parse(v.Trim().Replace(".", ",")))
                .ToArray();
            return values;
        }
        else if (variableType == typeof(double[]))
        {
            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(v => double.Parse(v.Trim().Replace(".", ",")))
                .ToArray();
            return values;
        }
        else if (variableType == typeof(int[,]))
        {
            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => int.Parse(v.Trim()))
                    .ToArray())
                .ToArray();
            if (rows.Length > 0 && rows[0].Length > 0)
            {
                var newArray = new int[rows.Length, rows[0].Length];
                for (int i = 0; i < rows.Length; i++)
                    for (int j = 0; j < rows[i].Length; j++)
                        newArray[i, j] = rows[i][j];
                return newArray;
            }
        }
        else if (variableType == typeof(float[,]))
        {
            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => float.Parse(v.Trim().Replace(".", ",")))
                    .ToArray())
                .ToArray();
            if (rows.Length > 0 && rows[0].Length > 0)
            {
                var newArray = new float[rows.Length, rows[0].Length];
                for (int i = 0; i < rows.Length; i++)
                    for (int j = 0; j < rows[i].Length; j++)
                        newArray[i, j] = rows[i][j];
                return newArray;
            }
        }
        else if (variableType == typeof(double[,]))
        {
            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => double.Parse(v.Trim().Replace(".", ",")))
                    .ToArray())
                .ToArray();
            if (rows.Length > 0 && rows[0].Length > 0)
            {
                var newArray = new double[rows.Length, rows[0].Length];
                for (int i = 0; i < rows.Length; i++)
                    for (int j = 0; j < rows[i].Length; j++)
                        newArray[i, j] = rows[i][j];
                return newArray;
            }
        }

        return variable;
    }

    public static string GetTrackerMethodCode(string codeId)
    {
        var q = "\"";
        var sb = new System.Text.StringBuilder();
        
        sb.AppendLine("public static class TestVariableTracker");
        sb.AppendLine("{");
        sb.AppendLine("    private static string _codeId;");
        sb.AppendLine("    private static string _userDataPath;");
        sb.AppendLine("    private static readonly HashSet<string> _mismatchKeys = new HashSet<string>();");
        sb.AppendLine("    private static int _currentStep = 0;");
        sb.AppendLine();
        sb.AppendLine("    public static void Initialize(string codeId, string userDataPath)");
        sb.AppendLine("    {");
        sb.AppendLine("        _codeId = codeId;");
        sb.AppendLine("        _userDataPath = userDataPath;");
        sb.AppendLine("        _mismatchKeys.Clear();");
        sb.AppendLine("        _currentStep = 0;");
        sb.AppendLine();
        sb.AppendLine("        File.AppendAllText(Path.Combine(Directory.GetCurrentDirectory(), " + q + "code_files" + q + ", " + q + "debug.txt" + q + "),");
        sb.AppendLine("            $" + q + "[{DateTime.Now}][TestVariableTracker] Initialized: codeId={codeId}, userDataPath={userDataPath}\\n" + q + ");");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    public static Dictionary<string, object> TrackVariables(int methodId, int lineNumber, params (string Name, object Value)[] variables)");
        sb.AppendLine("    {");
        sb.AppendLine("        try");
        sb.AppendLine("        {");
        sb.AppendLine("            _currentStep++;");
        sb.AppendLine();
        sb.AppendLine("            var valuesLines = new List<string>();");
        sb.AppendLine("            var mismatchesLines = new List<string>();");
        sb.AppendLine("            var userValues = new List<(string VariableName, string Value)>();");
        sb.AppendLine();
        sb.AppendLine("            // Читаем userdata файл, если он существует и не пуст");
        sb.AppendLine("            if (File.Exists(_userDataPath) && new FileInfo(_userDataPath).Length > 0)");
        sb.AppendLine("            {");
        sb.AppendLine("                var userData = File.ReadAllLines(_userDataPath);");
        sb.AppendLine("                userValues = userData");
        sb.AppendLine("                    .Where(l => !string.IsNullOrWhiteSpace(l))");
        sb.AppendLine("                    .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))");
        sb.AppendLine("                    .Where(parts => parts.Length >= 4 && int.TryParse(parts[0], out int step) && step == _currentStep && int.TryParse(parts[1], out int trackerId) && trackerId == methodId)");
        sb.AppendLine("                    .Select(parts => (VariableName: parts[2], Value: parts[3]))");
        sb.AppendLine("                    .ToList();");
        sb.AppendLine("            }");
        sb.AppendLine();
        sb.AppendLine("            var updatedValues = new Dictionary<string, object>();");
        sb.AppendLine();
        sb.AppendLine("            foreach (var (name, value) in variables)");
        sb.AppendLine("            {");
        sb.AppendLine("                string stringValue = value switch");
        sb.AppendLine("                {");
        sb.AppendLine("                    Array array when array.Rank == 1 => string.Join(\",\", array.Cast<object>().Select(x => x?.ToString() ?? " + q + "null" + q + ")),");
        sb.AppendLine("                    Array array when array.Rank == 2 => string.Join(\";\", Enumerable.Range(0, array.GetLength(0))");
        sb.AppendLine("                        .Select(i => string.Join(\",\", Enumerable.Range(0, array.GetLength(1))");
        sb.AppendLine("                            .Select(j => array.GetValue(i, j)?.ToString() ?? " + q + "null" + q + ")))),");
        sb.AppendLine("                    _ => value?.ToString() ?? " + q + "null" + q);
        sb.AppendLine("                };");
        sb.AppendLine();
        sb.AppendLine("                string typeName = value?.GetType().Name ?? " + q + "null" + q + ";");
        sb.AppendLine("                int rank = value is Array arr ? arr.Rank : 0;");
        sb.AppendLine("                if (rank == 1)");
        sb.AppendLine("                    typeName = $" + q + "{value.GetType().GetElementType().Name}[]" + q + ";");
        sb.AppendLine("                else if (rank == 2)");
        sb.AppendLine("                    typeName = $" + q + "{value.GetType().GetElementType().Name}[,]" + q + ";");
        sb.AppendLine();
        sb.AppendLine("                valuesLines.Add($" + q + "{_currentStep}//{methodId}//{name}//{typeName}//{rank}//{stringValue}" + q + ");");
        sb.AppendLine();
        sb.AppendLine("                var matchingUserValues = userValues.Where(uv => uv.VariableName == name).ToList();");
        sb.AppendLine("                foreach (var userValue in matchingUserValues)");
        sb.AppendLine("                {");
        sb.AppendLine("                    if (userValue.Value != stringValue)");
        sb.AppendLine("                    {");
        sb.AppendLine("                        mismatchesLines.Add($" + q + "{_currentStep}//{methodId}//{lineNumber}//{name}//{stringValue}//{userValue.Value}" + q + ");");
        sb.AppendLine("                    }");
        sb.AppendLine("                    updatedValues[name] = UpdateVariable(value, userValue.Value, value?.GetType());");
        sb.AppendLine("                }");
        sb.AppendLine();
        sb.AppendLine("                if (!matchingUserValues.Any())");
        sb.AppendLine("                {");
        sb.AppendLine("                    updatedValues[name] = value;");
        sb.AppendLine("                }");
        sb.AppendLine("            }");
        sb.AppendLine();
        sb.AppendLine("            var valuesPath = Path.Combine(Directory.GetCurrentDirectory(), " + q + "code_files" + q + ", $" + q + "{_codeId}values.txt" + q + ");");
        sb.AppendLine("            var mismatchesPath = Path.Combine(Directory.GetCurrentDirectory(), " + q + "code_files" + q + ", $" + q + "{_codeId}mismatches.txt" + q + ");");
        sb.AppendLine();
        sb.AppendLine("            if (!File.Exists(valuesPath))");
        sb.AppendLine("            {");
        sb.AppendLine("                File.WriteAllText(valuesPath, string.Empty);");
        sb.AppendLine("            }");
        sb.AppendLine("            if (!File.Exists(mismatchesPath))");
        sb.AppendLine("            {");
        sb.AppendLine("                File.WriteAllText(mismatchesPath, string.Empty);");
        sb.AppendLine("            }");
        sb.AppendLine();
        sb.AppendLine("            File.AppendAllLines(valuesPath, valuesLines);");
        sb.AppendLine("            File.AppendAllLines(mismatchesPath, mismatchesLines);");
        sb.AppendLine();
        sb.AppendLine("            // Выводим в stdout для парсинга ValueSubstitutionService");
        sb.AppendLine("            Console.WriteLine(string.Join(" + q + "\\n" + q + ", valuesLines));");
        sb.AppendLine("            Console.WriteLine(string.Join(" + q + "\\n" + q + ", mismatchesLines));");
        sb.AppendLine();
        sb.AppendLine("            return updatedValues;");
        sb.AppendLine("        }");
        sb.AppendLine("        catch (Exception ex)");
        sb.AppendLine("        {");
        sb.AppendLine("            return new Dictionary<string, object>();");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    private static object UpdateVariable(object variable, string userValue, Type variableType)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (variableType == null || userValue == null)");
        sb.AppendLine("            return variable;");
        sb.AppendLine();
        sb.AppendLine("        if (variableType == typeof(int))");
        sb.AppendLine("        {");
        sb.AppendLine("            if (int.TryParse(userValue, out int value))");
        sb.AppendLine("                return value;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(float))");
        sb.AppendLine("        {");
        sb.AppendLine("            if (float.TryParse(userValue.Replace(" + q + "." + q + ", " + q + "," + q + "), out float value))");
        sb.AppendLine("                return value;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(double))");
        sb.AppendLine("        {");
        sb.AppendLine("            if (double.TryParse(userValue.Replace(" + q + "." + q + ", " + q + "," + q + "), out double value))");
        sb.AppendLine("                return value;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(char))");
        sb.AppendLine("        {");
        sb.AppendLine("            if (userValue.StartsWith(" + q + "'" + q + ") && userValue.EndsWith(" + q + "'" + q + ") && userValue.Length == 3)");
        sb.AppendLine("                return userValue[1];");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(string))");
        sb.AppendLine("        {");
        sb.AppendLine("            if (userValue.StartsWith(" + q + "\\\"" + q + ") && userValue.EndsWith(" + q + "\\\"" + q + "))");
        sb.AppendLine("                return userValue.Substring(1, userValue.Length - 2);");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(int[]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(v => int.Parse(v.Trim()))");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            return values;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(float[]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(v => float.Parse(v.Trim().Replace(" + q + "." + q + ", " + q + "," + q + ")))");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            return values;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(double[]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var values = userValue.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(v => double.Parse(v.Trim().Replace(" + q + "." + q + ", " + q + "," + q + ")))");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            return values;");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(int[,]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                    .Select(v => int.Parse(v.Trim()))");
        sb.AppendLine("                    .ToArray())");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            if (rows.Length > 0 && rows[0].Length > 0)");
        sb.AppendLine("            {");
        sb.AppendLine("                var newArray = new int[rows.Length, rows[0].Length];");
        sb.AppendLine("                for (int i = 0; i < rows.Length; i++)");
        sb.AppendLine("                    for (int j = 0; j < rows[i].Length; j++)");
        sb.AppendLine("                        newArray[i, j] = rows[i][j];");
        sb.AppendLine("                return newArray;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(float[,]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                    .Select(v => float.Parse(v.Trim().Replace(" + q + "." + q + ", " + q + "," + q + ")))");
        sb.AppendLine("                    .ToArray())");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            if (rows.Length > 0 && rows[0].Length > 0)");
        sb.AppendLine("            {");
        sb.AppendLine("                var newArray = new float[rows.Length, rows[0].Length];");
        sb.AppendLine("                for (int i = 0; i < rows.Length; i++)");
        sb.AppendLine("                    for (int j = 0; j < rows[i].Length; j++)");
        sb.AppendLine("                        newArray[i, j] = rows[i][j];");
        sb.AppendLine("                return newArray;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine("        else if (variableType == typeof(double[,]))");
        sb.AppendLine("        {");
        sb.AppendLine("            var rows = userValue.Split(';', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                .Select(row => row.Split(',', StringSplitOptions.RemoveEmptyEntries)");
        sb.AppendLine("                    .Select(v => double.Parse(v.Trim().Replace(" + q + "." + q + ", " + q + "," + q + ")))");
        sb.AppendLine("                    .ToArray())");
        sb.AppendLine("                .ToArray();");
        sb.AppendLine("            if (rows.Length > 0 && rows[0].Length > 0)");
        sb.AppendLine("            {");
        sb.AppendLine("                var newArray = new double[rows.Length, rows[0].Length];");
        sb.AppendLine("                for (int i = 0; i < rows.Length; i++)");
        sb.AppendLine("                    for (int j = 0; j < rows[i].Length; j++)");
        sb.AppendLine("                        newArray[i, j] = rows[i][j];");
        sb.AppendLine("                return newArray;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        return variable;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        
        return sb.ToString();
    }
}
