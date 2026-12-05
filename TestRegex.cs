using System;
using System.Text.RegularExpressions;

class Program
{
    static void Main()
    {
        var pattern = @"^diff --git (?:""a/([^""]+)""|a/(\S+)) (?:""b/([^""]+)""|b/(\S+))$";
        var test = @"diff --git ""a/src/\331\201\330\247\333\214\331\204.cs"" ""b/src/\331\201\330\247\333\214\331\204.cs""";

        var regex = new Regex(pattern);
        var match = regex.Match(test);

        Console.WriteLine($"Success: {match.Success}");
        Console.WriteLine($"Groups.Count: {match.Groups.Count}");
        Console.WriteLine($"Condition Groups.Count > 4: {match.Groups.Count > 4}");

        for (int i = 0; i < match.Groups.Count; i++)
        {
            Console.WriteLine($"Group {i}: '{match.Groups[i].Value}' (Success: {match.Groups[i].Success})");
        }

        Console.WriteLine("\nExtraction logic:");
        if (match.Success && match.Groups.Count > 4)
        {
            var path = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Value;
            Console.WriteLine($"Extracted path (before unquote): '{path}'");
        }
    }
}
