using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hamgam.Product.Contracts;

namespace Hamgam.Product.Domain;

public sealed class FormulaException(string code, string? identifier = null, int? position = null) : Exception(code)
{
    public string Code { get; } = code;
    public string? Identifier { get; } = identifier;
    public int? Position { get; } = position;
}

public static class FormulaNumber
{
    private const string Format = "0.############################";
    public static string Text(decimal value) => value.ToString(Format, CultureInfo.InvariantCulture);

    public static bool TryParse(string? value, out decimal result)
    {
        result = 0;
        if (value is null || value.Length > 64) return false;
        var text = value.Trim();
        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out result)) return false;

        // Decimal.TryParse can silently round input. Compare the canonical text.
        var magnitude = text.TrimStart('+', '-').TrimStart('0');
        if (magnitude.Contains('.')) magnitude = magnitude.TrimEnd('0').TrimEnd('.');
        if (magnitude.Length == 0 || magnitude.StartsWith('.')) magnitude = "0" + magnitude;
        return (result < 0 && text.StartsWith('-') ? "-" : "") + magnitude == Text(result);
    }
}

public sealed class FormulaEvaluator
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> Functions = new(Names)
        { "SUM", "MIN", "MAX", "ABS", "ROUND", "ROUNDUP", "ROUNDDOWN", "IF" };
    private readonly FormulaProgram program;
    private readonly Func<Dictionary<string, decimal>, decimal>[] expressions;

    public FormulaEvaluator(FormulaProgram program)
    {
        this.program = program;
        if (program.Variables is not { Count: <= FormulaProgram.RowLimit } ||
            program.Formulas is not { Count: > 0 and <= FormulaProgram.RowLimit })
            throw new FormulaException("InvalidDefinition");

        var available = new HashSet<string>(Names);
        foreach (var variable in program.Variables)
        {
            if (variable is null || !ValidLabel(variable.Label) || variable.UnitLabel?.Length > FormulaProgram.UnitLimit)
                throw new FormulaException("InvalidDefinition", variable?.Identifier);
            AddIdentifier(available, variable.Identifier);
        }

        expressions = new Func<Dictionary<string, decimal>, decimal>[program.Formulas.Count];
        for (var i = 0; i < expressions.Length; i++)
        {
            var formula = program.Formulas[i];
            if (formula is null || !ValidLabel(formula.Label))
                throw new FormulaException("InvalidDefinition", formula?.Identifier);
            ValidateIdentifier(available, formula.Identifier);
            expressions[i] = new Parser(formula, available).Parse();
            available.Add(formula.Identifier);
        }
    }

    public IReadOnlyList<decimal> Evaluate(IReadOnlyList<KeyValuePair<string, decimal>> inputs)
    {
        if (inputs.Count > FormulaProgram.RowLimit) throw new FormulaException("InvalidInput");
        var supplied = new Dictionary<string, decimal>(Names);
        var variables = program.Variables.ToDictionary(x => x.Identifier, Names);
        foreach (var (identifier, value) in inputs)
        {
            if (!variables.ContainsKey(identifier)) throw new FormulaException("UnknownInput", identifier);
            if (!supplied.TryAdd(identifier, value)) throw new FormulaException("DuplicateInput", identifier);
        }
        foreach (var variable in program.Variables)
        {
            if (supplied.ContainsKey(variable.Identifier)) continue;
            supplied.Add(variable.Identifier, variable.DefaultValue ?? throw new FormulaException("MissingInput", variable.Identifier));
        }

        var results = new decimal[expressions.Length];
        for (var i = 0; i < results.Length; i++)
        {
            var identifier = program.Formulas[i].Identifier;
            try { results[i] = expressions[i](supplied); }
            catch (DivideByZeroException) { throw new FormulaException("DivisionByZero", identifier); }
            catch (OverflowException) { throw new FormulaException("Overflow", identifier); }
            catch (FormulaException ex) { throw new FormulaException(ex.Code, identifier); }
            supplied.Add(identifier, results[i]);
        }
        return results;
    }

    private static bool ValidLabel(string? label) =>
        !string.IsNullOrWhiteSpace(label) && label.Length <= FormulaProgram.LabelLimit;
    private static bool IsNameStart(char c) => char.IsAsciiLetter(c) || c == '_';
    private static bool IsNamePart(char c) => IsNameStart(c) || char.IsAsciiDigit(c);
    private static void ValidateIdentifier(HashSet<string> available, string identifier)
    {
        if (identifier is not { Length: > 0 and <= FormulaProgram.IdentifierLimit } ||
            !IsNameStart(identifier[0]) || !identifier.All(IsNamePart) || Functions.Contains(identifier))
            throw new FormulaException("InvalidIdentifier", identifier);
        if (available.Contains(identifier)) throw new FormulaException("DuplicateIdentifier", identifier);
    }
    private static void AddIdentifier(HashSet<string> available, string identifier)
    {
        ValidateIdentifier(available, identifier);
        available.Add(identifier);
    }

    private sealed class Parser(FormulaExpression formula, HashSet<string> available)
    {
        private const int MaxTokens = 256;
        private const int MaxDepth = 32;
        private readonly string source = formula.Expression;
        private string token = "";
        private int start, offset, tokens;

        public Func<Dictionary<string, decimal>, decimal> Parse()
        {
            if (string.IsNullOrWhiteSpace(source)) throw Error("Syntax");
            if (source.Length > FormulaProgram.ExpressionLimit) throw Error("Complexity");
            Next();
            if (token == "=") Next();
            var result = Expression(1, 0);
            if (token.Length != 0) throw Error("Syntax");
            return result;
        }

        private Func<Dictionary<string, decimal>, decimal> Expression(int minimum, int depth)
        {
            var left = Primary(depth);
            while (Precedence(token) >= minimum)
            {
                var op = token;
                var precedence = Precedence(op);
                Next();
                var right = Expression(precedence + 1, depth + 1);
                left = Binary(op, left, right);
            }
            return left;
        }

        private Func<Dictionary<string, decimal>, decimal> Primary(int depth)
        {
            if (depth >= MaxDepth) throw Error("Complexity");
            if (token == "+" || token == "-")
            {
                var negative = token == "-";
                Next();
                var operand = Primary(depth + 1);
                return negative ? values => -operand(values) : operand;
            }
            var result = Atom(depth);
            while (token == "%")
            {
                Next();
                var operand = result;
                result = values => operand(values) / 100;
            }
            return result;
        }

        private Func<Dictionary<string, decimal>, decimal> Atom(int depth)
        {
            if (token == "(")
            {
                Next();
                var result = Expression(1, depth + 1);
                Expect(")");
                return result;
            }
            if (token.Length == 0) throw Error("Syntax");
            if (char.IsAsciiDigit(token[0]) || token[0] == '.')
            {
                if (!FormulaNumber.TryParse(token, out var number)) throw Error("InvalidNumber");
                Next();
                return _ => number;
            }
            if (!IsNameStart(token[0])) throw Error("Syntax");
            var name = token;
            var position = start + 1;
            Next();
            if (token == "(") return Function(name.ToUpperInvariant(), position, depth);
            if (!available.Contains(name)) throw new FormulaException("UnknownReference", formula.Identifier, position);
            return values => values[name];
        }

        private Func<Dictionary<string, decimal>, decimal> Function(string name, int position, int depth)
        {
            if (!Functions.Contains(name)) throw new FormulaException("UnknownFunction", formula.Identifier, position);
            Next();
            var args = new List<Func<Dictionary<string, decimal>, decimal>>();
            if (token != ")")
            {
                args.Add(Expression(1, depth + 1));
                while (token == ",")
                {
                    Next();
                    args.Add(Expression(1, depth + 1));
                }
            }
            Expect(")");
            var valid = name switch
            {
                "IF" => args.Count == 3,
                "ABS" => args.Count == 1,
                "ROUND" or "ROUNDUP" or "ROUNDDOWN" => args.Count == 2,
                _ => args.Count > 0
            };
            if (!valid) throw new FormulaException("InvalidArguments", formula.Identifier, position);
            return name switch
            {
                "IF" => values => args[0](values) != 0 ? args[1](values) : args[2](values),
                "ABS" => values => Math.Abs(args[0](values)),
                "SUM" => values => args.Sum(arg => arg(values)),
                "MIN" => values => args.Min(arg => arg(values)),
                "MAX" => values => args.Max(arg => arg(values)),
                _ => values => Round(args[0](values), args[1](values), name)
            };
        }

        private void Expect(string expected)
        {
            if (token != expected) throw Error("Syntax");
            Next();
        }

        private void Next()
        {
            while (offset < source.Length && char.IsWhiteSpace(source[offset])) offset++;
            start = offset;
            if (offset == source.Length) { token = ""; return; }
            if (++tokens > MaxTokens) throw Error("Complexity");
            var first = source[offset++];
            if (IsNameStart(first))
            {
                while (offset < source.Length && IsNamePart(source[offset])) offset++;
            }
            else if (char.IsAsciiDigit(first) || first == '.')
            {
                while (offset < source.Length && (char.IsAsciiDigit(source[offset]) || source[offset] == '.')) offset++;
            }
            else if (offset < source.Length && ((first == '<' && source[offset] is '=' or '>') ||
                         (first == '>' && source[offset] == '=')))
                offset++;
            token = source[start..offset];
        }

        private FormulaException Error(string code) => new(code, formula.Identifier, start + 1);

        private static int Precedence(string op) => op switch
        {
            "=" or "<>" or "<" or "<=" or ">" or ">=" => 1,
            "+" or "-" => 2,
            "*" or "/" => 3,
            "^" => 4,
            _ => 0
        };

        private static Func<Dictionary<string, decimal>, decimal> Binary(string op,
            Func<Dictionary<string, decimal>, decimal> left, Func<Dictionary<string, decimal>, decimal> right) =>
            values => Apply(op, left(values), right(values));

        private static decimal Apply(string op, decimal left, decimal right) => op switch
        {
            "+" => left + right,
            "-" => left - right,
            "*" => left * right,
            "/" => left / right,
            "^" => Power(left, right),
            "=" => left == right ? 1 : 0,
            "<>" => left != right ? 1 : 0,
            "<" => left < right ? 1 : 0,
            "<=" => left <= right ? 1 : 0,
            ">" => left > right ? 1 : 0,
            ">=" => left >= right ? 1 : 0,
            _ => throw new InvalidOperationException()
        };

        private static decimal Power(decimal number, decimal exponent)
        {
            if (exponent != decimal.Truncate(exponent) || exponent is < -100 or > 100 || (exponent == 0 && number == 0))
                throw new FormulaException("InvalidArguments");
            if (exponent < 0) number = 1 / number;
            var result = 1m;
            for (var remaining = Math.Abs((int)exponent); remaining > 0; remaining /= 2)
            {
                if (remaining % 2 == 1) result *= number;
                if (remaining > 1) number *= number;
            }
            return result;
        }

        private static decimal Round(decimal number, decimal digits, string mode)
        {
            if (digits != decimal.Truncate(digits) || digits is < -28 or > 28)
                throw new FormulaException("InvalidArguments");
            var step = 1m;
            for (var i = 0; i < digits; i++) step /= 10;
            for (var i = 0; i > digits; i--) step *= 10;
            var remainder = number % step;
            var truncated = number - remainder;
            var distance = Math.Abs(remainder);
            var increment = mode == "ROUNDUP" && distance != 0 ||
                mode == "ROUND" && distance >= step - distance;
            return increment ? truncated + Math.Sign(number) * step : truncated;
        }
    }
}
