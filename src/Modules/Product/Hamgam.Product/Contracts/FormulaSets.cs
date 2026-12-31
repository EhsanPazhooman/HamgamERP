using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Product.Contracts;

public sealed record FormulaVariable(string Identifier, string Label, string? UnitLabel, decimal? DefaultValue);
public sealed record FormulaBinding(string Kind, string Id)
{
    public const string Product = "Product";
    public const string Bundle = "Bundle";
}
public sealed record FormulaExpression(string Identifier, string Label, string Expression, FormulaBinding? Binding = null);
public sealed record FormulaProgram(IReadOnlyList<FormulaVariable> Variables, IReadOnlyList<FormulaExpression> Formulas)
{
    public const int RowLimit = 64;
    public const int IdentifierLimit = 64;
    public const int LabelLimit = 200;
    public const int UnitLimit = 64;
    public const int ExpressionLimit = 1024;
}
public sealed record FormulaSetDefinition(string Code, string Name, string? Description, FormulaProgram Program)
{
    public const int CodeLimit = 100;
    public const int NameLimit = 200;
    public const int DescriptionLimit = 2000;
}
public sealed record FormulaSetSummary(Guid Id, string Code, string Name, string? Description, bool Active, string Version);
public sealed record FormulaSetDetail(FormulaSetSummary Set, FormulaProgram Program);
public enum FormulaWriteCode { Success, NotFound, DuplicateCode, StaleConflict }
public sealed record FormulaWriteResult(FormulaWriteCode Code, Guid? Id = null);

public interface IFormulaSetStore
{
    Task<IReadOnlyList<FormulaSetSummary>> SearchAsync(CompanyId company, string query, int offset, int limit, CancellationToken ct,
        bool activeOnly = false);
    Task<FormulaSetDetail?> ReadAsync(CompanyId company, Guid id, CancellationToken ct);
    Task<FormulaWriteResult> SaveAsync(CompanyId company, Guid? id, string? version, FormulaSetDefinition definition, CancellationToken ct);
    Task<FormulaWriteResult> DeactivateAsync(CompanyId company, Guid id, string version, CancellationToken ct);
}
