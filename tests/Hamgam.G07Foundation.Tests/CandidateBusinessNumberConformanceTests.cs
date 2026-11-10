using System.Text;
using System.Text.Json;
using System.Globalization;
using Xunit;

// TEST ONLY: P0.2-RC2 is a non-binding candidate, not production validation or a deployment control.
public sealed class CandidateBusinessNumberConformanceTests
{
    private sealed record CandidateValue(string Display, string Key);

    [Fact]
    public void Candidate_golden_fixture_has_50_unique_vectors_and_exact_expected_utf16_keys()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "candidate-golden-p02-rc2.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        Assert.Equal("candidate-golden-1", root.GetProperty("schemaVersion").GetString());
        Assert.Equal("CANDIDATE / NOT APPROVED", root.GetProperty("status").GetString());
        var vectors = root.GetProperty("vectors").EnumerateArray().ToArray();
        Assert.Equal(50, vectors.Length);
        var ids = vectors.Select(v => v.GetProperty("id").GetString()).ToArray();
        Assert.Equal(Enumerable.Range(1, 50).Select(i => $"TV-{i:D2}"), ids.OrderBy(x => x, StringComparer.Ordinal));
        foreach (var vector in vectors)
        {
            string id = vector.GetProperty("id").GetString()!;
            string category = vector.GetProperty("category").GetString()!;
            Assert.Contains(category, new[] { "pure-validation", "pure-equality", "scope-key-only", "history-key-only", "concurrency-key-only" });
            Assert.Equal($"P0.2-RC2 {id}", vector.GetProperty("sourceVector").GetString());
            if (category.EndsWith("-key-only", StringComparison.Ordinal))
                Assert.Contains("NOT TESTED", vector.GetProperty("policyExpectation").GetString()!);
            var a = CheckGoldenInput(vector.GetProperty("a"), id);
            var b = vector.GetProperty("b");
            if (b.ValueKind == JsonValueKind.Null)
                Assert.Equal(JsonValueKind.Null, vector.GetProperty("expectedKeyEqual").ValueKind);
            else
            {
                var bResult = CheckGoldenInput(b, id);
                Assert.NotNull(a); Assert.NotNull(bResult);
                Assert.Equal(vector.GetProperty("expectedKeyEqual").GetBoolean(), string.Equals(a.Key, bResult.Key, StringComparison.Ordinal));
            }
        }
    }

    private static CandidateValue? CheckGoldenInput(JsonElement expected, string id)
    {
        string original = FromUtf16Units(expected.GetProperty("inputUtf16"));
        var result = EvaluateCandidate(original);
        bool valid = expected.GetProperty("expectedValid").GetBoolean();
        Assert.True((result is not null) == valid, id);
        var key = expected.GetProperty("expectedKeyUtf16");
        if (!valid) { Assert.Equal(JsonValueKind.Null, key.ValueKind); return null; }
        Assert.NotNull(result);
        Assert.Equal(original, result.Display);
        Assert.Equal(FromUtf16Units(key), result.Key);
        return result;
    }

    private static string FromUtf16Units(JsonElement units)
    {
        var chars = new List<char>();
        foreach (var unit in units.EnumerateArray())
        {
            string hex = unit.GetString()!;
            Assert.Matches("^[0-9A-F]{4}$", hex);
            chars.Add((char)ushort.Parse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
        }
        return new string(chars.ToArray());
    }

    private static bool ArabicLetter(char c) => c is >= '\u0621' and <= '\u063a' or >= '\u0641' and <= '\u064a'
        or '\u067e' or '\u0686' or '\u0698' or '\u06a9' or '\u06af' or '\u06cc';
    private static bool LetterOrDigit(char c) => ArabicLetter(c) || c is >= 'A' and <= 'Z' or >= 'a' and <= 'z'
        or >= '0' and <= '9' or >= '\u0660' and <= '\u0669' or >= '\u06f0' and <= '\u06f9';
    private static bool Allowed(char c) => LetterOrDigit(c) || c is ' ' or '-' or '_' or '/' or '.' or '\u200c';

    private static CandidateValue? EvaluateCandidate(string? input)
    {
        if (string.IsNullOrEmpty(input)) return null;
        // No surrogate or supplementary code point is in the candidate raw whitelist.
        foreach (char c in input)
            if (char.IsSurrogate(c) || !(Allowed(c) || c is '\u0653' or '\u0654' or '\u0655')) return null;
        string normalized = input.Normalize(NormalizationForm.FormC);
        if (normalized.Length == 0 || !LetterOrDigit(normalized[0]) || !LetterOrDigit(normalized[^1])) return null;
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            if (!Allowed(c)) return null; // Includes any combining mark remaining after NFC.
            if (c == ' ' && i > 0 && normalized[i - 1] == ' ') return null;
            if (c == '\u200c' && (i == 0 || i == normalized.Length - 1 ||
                !ArabicLetter(normalized[i - 1]) || !ArabicLetter(normalized[i + 1]))) return null;
        }
        var key = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
            key.Append(c switch
            {
                >= 'A' and <= 'Z' => (char)(c + ('a' - 'A')),
                '\u0643' => '\u06a9', '\u064a' => '\u06cc',
                >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
                >= '\u06f0' and <= '\u06f9' => (char)('0' + c - '\u06f0'),
                _ => c
            });
        return new CandidateValue(input, key.ToString());
    }

    // Expected values below are manually transcribed from RC2, not generated by the evaluator.
    [Theory]
    [InlineData("TV-01", "CO-Ab12", "co-aB12", true)]
    [InlineData("TV-02", "CO-001", "CO-002", false)]
    [InlineData("TV-04", "\u0622", "\u0627\u0653", true)]
    [InlineData("TV-05", "\u0623", "\u0627\u0654", true)]
    [InlineData("TV-06", "\u06a9-\u06f1", "\u0643-\u06f1", true)]
    [InlineData("TV-07", "\u06cc-\u06f1", "\u064a-\u06f1", true)]
    [InlineData("TV-08", "CO-\u06f1\u06f2\u06f3", "CO-123", true)]
    [InlineData("TV-09", "CO-\u0661\u0662\u0663", "CO-\u06f1\u06f2\u06f3", true)]
    [InlineData("TV-10", "CO-O1", "CO-01", false)]
    [InlineData("TV-34", "\u0645\u064a\u200c\u0631\u0648\u0645", "\u0645\u06cc\u200c\u0631\u0648\u0645", true)]
    [InlineData("TV-35", "\u0645\u06cc\u200c\u0631\u0648\u0645", "\u0645\u06cc\u0631\u0648\u0645", false)]
    [InlineData("TV-43", "\u0643-\u0661\u0662\u0663", "\u06a9-\u06f1\u06f2\u06f3", true)]
    [InlineData("TV-44", "CO-123", "co-\u0661\u0662\u0663", true)]
    [InlineData("TV-45", "\u0649-\u06f1", "\u06cc-\u06f1", false)]
    [InlineData("TV-46", "\u06a9-\u0661\u0662", "\u0643-\u06f1\u06f2", true)]
    [InlineData("TV-50", "\u0645\u06cc\u200c\u0631\u0648\u0645", "\u0645\u064a\u200c\u0631\u0648\u0645", true)]
    public void Candidate_pure_equality_vectors(string id, string a, string b, bool expectedEqual)
    {
        var left = EvaluateCandidate(a); var right = EvaluateCandidate(b);
        Assert.True(left is not null && right is not null, id);
        Assert.Equal(expectedEqual, string.Equals(left!.Key, right!.Key, StringComparison.Ordinal));
        Assert.Equal(a, left.Display); Assert.Equal(b, right.Display);
    }

    [Theory]
    [InlineData("TV-03", "CO/2026-001", true)]
    [InlineData("TV-11", "CO 12", true)]
    [InlineData("TV-12", " CO-12", false)]
    [InlineData("TV-13", "CO-12 ", false)]
    [InlineData("TV-14", "CO  12", false)]
    [InlineData("TV-15", "CO\0" + "12", false)]
    [InlineData("TV-16", "CO\t12", false)]
    [InlineData("TV-17", "CO\u200b12", false)]
    [InlineData("TV-18", "CO\u00a012", false)]
    [InlineData("TV-19", "CO\u200c12", false)]
    [InlineData("TV-20", "CO\u200d12", false)]
    [InlineData("TV-21", "CO\u202e12", false)]
    [InlineData("TV-22", "CO\ud800" + "12", false)]
    [InlineData("TV-23", "CO\udc00" + "12", false)]
    [InlineData("TV-24", "CO-\u00e9", false)]
    [InlineData("TV-25", "CO-e\u0301", false)]
    [InlineData("TV-26", "CO-\u212a", false)]
    [InlineData("TV-27", "CO-\uff21", false)]
    [InlineData("TV-28", "CO-\u064012", false)]
    [InlineData("TV-33", "\u0645\u06cc\u200c\u0631\u0648\u0645", true)]
    [InlineData("TV-36", "\u200c\u0645\u06cc\u0631\u0648\u0645", false)]
    [InlineData("TV-37", "\u0645\u06cc\u0631\u0648\u0645\u200c", false)]
    [InlineData("TV-38", "\u0645\u06cc\u200c\u200c\u0631\u0648\u0645", false)]
    [InlineData("TV-39", "\u0645\u06cc\u200c-\u0631\u0648\u0645", false)]
    [InlineData("TV-40", "\u0645\u06cc \u200c\u0631\u0648\u0645", false)]
    [InlineData("TV-41", "\u0645\u06cc\u200c1", false)]
    [InlineData("TV-42", "A\u200c\u0628", false)]
    public void Candidate_pure_validation_vectors(string id, string value, bool expectedValid)
    {
        var result = EvaluateCandidate(value);
        Assert.True((result is not null) == expectedValid, id);
        if (result is not null) Assert.Equal(value, result.Display);
    }

    [Theory]
    [InlineData("CO-Ab12", "co-ab12")]
    [InlineData("\u0627\u0653", "\u0622")]
    [InlineData("\u0627\u0654", "\u0623")]
    [InlineData("\u0643-\u0661\u0662\u0663", "\u06a9-123")]
    [InlineData("\u0645\u064a\u200c\u0631\u0648\u0645", "\u0645\u06cc\u200c\u0631\u0648\u0645")]
    public void Candidate_exact_key_and_original_display(string original, string expectedKey)
    {
        var result = EvaluateCandidate(original);
        Assert.NotNull(result); Assert.Equal(expectedKey, result.Key); Assert.Equal(original, result.Display);
    }

    [Theory]
    [InlineData("TV-29", "CO-\u06f1\u06f2", "CO-\u0661\u0662")]
    [InlineData("TV-30", "CO-\u06f1\u06f2", "CO-12")]
    [InlineData("TV-31", "CO-\u06f1\u06f2", "co-\u0661\u0662")]
    [InlineData("TV-32", "CO-\u06f1\u06f2", "co-\u0661\u0662")]
    [InlineData("TV-47", "\u0645\u06cc\u200c\u0631\u0648\u0645", "\u0645\u064a\u200c\u0631\u0648\u0645")]
    [InlineData("TV-48", "\u06a9-\u06f1\u06f2", "\u0643-\u0661\u0662")]
    [InlineData("TV-49", "\u06a9-\u06f1\u06f2", "\u0643-\u0661\u0662")]
    public void Candidate_scoped_history_and_concurrency_vectors_key_comparison_only(string id, string a, string b)
    {
        var left = EvaluateCandidate(a); var right = EvaluateCandidate(b);
        Assert.True(left is not null && right is not null, id);
        Assert.True(string.Equals(left!.Key, right!.Key, StringComparison.Ordinal), id);
        // This does not test company isolation, ownership, historical non-reuse or concurrent commits.
    }

    [Fact]
    public void Candidate_additional_raw_and_combining_boundaries()
    {
        Assert.Null(EvaluateCandidate(null)); Assert.Null(EvaluateCandidate(""));
        Assert.Null(EvaluateCandidate("\u0628\u0653")); // mark remains uncomposed
        Assert.Null(EvaluateCandidate("A\U0001f600"));
        Assert.NotNull(EvaluateCandidate("A--B")); // RC2 does not prohibit repeated separators.
    }
}
