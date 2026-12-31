using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Xunit;

public sealed class FormulaEvaluatorTests
{
    [Theory]
    [InlineData("=SUM(2, MIN(9, MAX(1, 3)), ABS(-4))", "9")]
    [InlineData("2 + 3 * (4 - 1) ^ 2 + 50%", "29.5")]
    [InlineData("2 ^ -3", "0.125")]
    [InlineData("IF((2 <= 2), IF(3 <> 4, 7, 1 / 0), 1 / 0)", "7")]
    [InlineData("IF(2 > 3, 1 / 0, IF(4 >= 3, 8, 0))", "8")]
    [InlineData("IF(2 = 2, 0.1 + 0.2, 1 / 0)", "0.3")]
    [InlineData("ROUND(-2.55, 1)", "-2.6")]
    [InlineData("ROUNDUP(-2.51, 1)", "-2.6")]
    [InlineData("ROUNDDOWN(-2.59, 1)", "-2.5")]
    [InlineData("ROUND(125, -1) + ROUNDUP(120, -1) + ROUNDDOWN(129, -1)", "370")]
    [InlineData("ROUND(0.0000000000000000000000000001, 28)", "0.0000000000000000000000000001")]
    [InlineData("ROUNDDOWN(79228162514264337593543950335, 28)", "79228162514264337593543950335")]
    public void Evaluates_decimal_functions_and_only_the_selected_branch(string expression, string expected)
    {
        var evaluator = new FormulaEvaluator(new([], [new("result", "Result", expression)]));
        Assert.Equal(expected, FormulaNumber.Text(Assert.Single(evaluator.Evaluate([]))));
    }

    [Theory]
    [InlineData("IF(0, 1 / 0, 2", "Syntax")]
    [InlineData("IF(0, later, 2)", "UnknownReference")]
    [InlineData("result + 1", "UnknownReference")]
    [InlineData("SUM()", "InvalidArguments")]
    [InlineData("ABS(1, 2)", "InvalidArguments")]
    [InlineData("ROUND(2, 0.5)", "InvalidArguments")]
    [InlineData("ROUND(2, 29)", "InvalidArguments")]
    [InlineData("1 / (2 - 2)", "DivisionByZero")]
    [InlineData("79228162514264337593543950335 + 1", "Overflow")]
    [InlineData("0.00000000000000000000000000001", "InvalidNumber")]
    [InlineData("IF(1, 5, WEBSERVICE(0))", "UnknownFunction")]
    [InlineData("[workbook]Sheet!A1", "Syntax")]
    [InlineData("2; 4", "Syntax")]
    public void Rejects_bad_syntax_references_and_calculations(string expression, string code)
    {
        var error = Assert.Throws<FormulaException>(() =>
            new FormulaEvaluator(new([], [new("result", "Result", expression), new("later", "Later", "2")])).Evaluate([]));
        Assert.Equal(code, error.Code);
        Assert.Equal("result", error.Identifier);
    }

    [Fact]
    public void Applies_defaults_overrides_and_ordered_references_without_changing_the_program()
    {
        var program = new FormulaProgram(
            [new("Length", "Length", "m", 2.5m), new("width", "Width", "m", null)],
            [new("area", "Area", "length * width"), new("total", "Total", "AREA * 2")]);
        var evaluator = new FormulaEvaluator(program);
        Assert.Equal(new[] { 10m, 20m }, evaluator.Evaluate([new("WIDTH", 4)]));
        Assert.Equal(new[] { 4m, 8m }, evaluator.Evaluate([new("length", 1), new("width", 4)]));
        Assert.Equal(2.5m, program.Variables[0].DefaultValue);
        Assert.Equal("MissingInput", Assert.Throws<FormulaException>(() => evaluator.Evaluate([])).Code);
        Assert.Equal("DuplicateInput", Assert.Throws<FormulaException>(() => evaluator.Evaluate([new("width", 1), new("Width", 2)])).Code);
        Assert.Equal("UnknownInput", Assert.Throws<FormulaException>(() => evaluator.Evaluate([new("area", 1)])).Code);
    }

    [Fact]
    public void Rejects_name_collisions_reserved_identifiers_and_excessive_work()
    {
        FormulaException Error(FormulaVariable[] variables, FormulaExpression[] formulas) =>
            Assert.Throws<FormulaException>(() => new FormulaEvaluator(new(variables, formulas)));
        Assert.Equal("InvalidIdentifier", Error([], [new("IF", "Result", "1")]).Code);
        Assert.Equal("InvalidIdentifier", Error([], [new("2bad", "Result", "1")]).Code);
        Assert.Equal("DuplicateIdentifier", Error([new("Width", "Width", null, 1)], [new("width", "Result", "1")]).Code);
        Assert.Equal("Complexity", Error([], [new("value", "Result", new string('(', 40) + "1" + new string(')', 40))]).Code);
        Assert.Equal("Complexity", Error([], [new("value", "Result", string.Join("+", Enumerable.Repeat("1", 140)))]).Code);
        Assert.Equal("Complexity", Error([], [new("value", "Result", new string('1', 1025))]).Code);
        Assert.Equal("InvalidDefinition", Error([], Enumerable.Repeat(new FormulaExpression("value", "Result", "1"), 65).ToArray()).Code);
    }
}
