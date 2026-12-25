using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Sales.Domain;

// Calculated read values use the exact coefficients of captured decimal facts.
// A multiplication can exceed Decimal's precision even when both inputs fit.
public static class SalesOrderAmounts
{
    public sealed record CalculatedAmount(string Amount, CurrencyId Currency);
    public sealed record FinancialTotals(CalculatedAmount Gross, CalculatedAmount Discount, CalculatedAmount Net);

    public static FinancialTotals? WithDiscount(IReadOnlyList<DerivedSalesOrderLine> lines, decimal discount)
    {
        var gross = Total(lines);
        if (gross is null || discount < 0 || gross.Currency.Value != "IRR") return null;
        var digits = gross.Amount.Split('.');
        var grossScale = digits.Length == 2 ? digits[1].Length : 0;
        var grossCoefficient = BigInteger.Parse(string.Concat(digits), CultureInfo.InvariantCulture);
        var d = Parts(discount);
        var scale = Math.Max(grossScale, d.Scale);
        var net = grossCoefficient * BigInteger.Pow(10, scale - grossScale) - d.Coefficient * BigInteger.Pow(10, scale - d.Scale);
        if (net.Sign < 0) return null;
        return new(gross, new(Format(d.Coefficient,d.Scale),gross.Currency), new(Format(net,scale),gross.Currency));
    }

    private static (BigInteger Coefficient, int Scale) Parts(decimal value)
    {
        var bits = decimal.GetBits(value);
        var coefficient = (BigInteger)(uint)bits[0] + ((BigInteger)(uint)bits[1] << 32) + ((BigInteger)(uint)bits[2] << 64);
        return (bits[3] < 0 ? -coefficient : coefficient, (bits[3] >> 16) & 0xFF);
    }

    private static (BigInteger Coefficient, int Scale) Multiply(decimal quantity, decimal price)
    {
        var left = Parts(quantity);
        var right = Parts(price);
        return (left.Coefficient * right.Coefficient, left.Scale + right.Scale);
    }

    private static string Format(BigInteger coefficient, int scale)
    {
        if (coefficient.IsZero) return "0";
        var digits = BigInteger.Abs(coefficient).ToString(CultureInfo.InvariantCulture).PadLeft(scale + 1, '0');
        var amount = scale == 0 ? digits : digits.Insert(digits.Length - scale, ".").TrimEnd('0').TrimEnd('.');
        return coefficient.Sign < 0 ? "-" + amount : amount;
    }

    public static CalculatedAmount? Line(DerivedSalesOrderLine line)
    {
        if (line.Price is null) return null;
        var value = Multiply(line.Quantity.Amount, line.Price.Amount);
        return new(Format(value.Coefficient,value.Scale),line.Price.Currency);
    }

    public static CalculatedAmount? Total(IReadOnlyList<DerivedSalesOrderLine> lines)
    {
        if (lines.Count == 0 || lines.Any(line=>line.Price is null) || lines.Select(line=>line.Price!.Currency).Distinct().Count()!=1) return null;
        var values = lines.Select(line=>Multiply(line.Quantity.Amount,line.Price!.Amount)).ToArray();
        var scale = values.Max(value=>value.Scale);
        var total = values.Aggregate(BigInteger.Zero,(sum,value)=>sum+value.Coefficient*BigInteger.Pow(10,scale-value.Scale));
        return new(Format(total,scale),lines[0].Price!.Currency);
    }
}
