using Hamgam.Application.Foundation;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Hamgam.ApiHost.G12;

public static class G12FormulaSets
{
    public sealed record VariableInput(string Identifier, string Label, string? UnitLabel, string? DefaultValue);
    public sealed record ProgramInput(VariableInput[] Variables, FormulaExpression[] Formulas);
    public sealed record SetInput(string Code, string Name, string? Description, ProgramInput Program, string? ExpectedVersion);
    public sealed record ValueInput(string Identifier, string Value);
    public sealed record PreviewInput(ProgramInput Program, ValueInput[] Inputs);
    public sealed record VersionInput(string ExpectedVersion);
    public sealed record OrderPreviewInput(string ExpectedVersion, ValueInput[] Inputs, string? PreviewId);

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var sets = endpoints.MapGroup("/candidate/formula-sets").WithMetadata(new RequestSizeLimitAttribute(512 * 1024))
            .AddEndpointFilter(HandleFormulaErrors);
        sets.MapGet("", async (FormulaSetService service, string? q, string? cursor, CancellationToken ct) =>
            Reply(await service.SearchAsync(q, cursor, ct)));
        sets.MapGet("/{id:guid}", async (FormulaSetService service, Guid id, CancellationToken ct) =>
        {
            var result = await service.ReadAsync(id, ct);
            if (result.Value is not { } view) return Error(result.Code);
            return Results.Ok(new
            {
                view.Detail.Set,
                program = new
                {
                    variables = view.Detail.Program.Variables.Select(VariableView),
                    view.Detail.Program.Formulas
                },
                view.Targets
            });
        });
        sets.MapPost("", (FormulaSetService service, SetInput input, CancellationToken ct) => SaveAsync(service, null, input, ct));
        sets.MapPut("/{id:guid}", (FormulaSetService service, Guid id, SetInput input, CancellationToken ct) => SaveAsync(service, id, input, ct));
        sets.MapPost("/{id:guid}/deactivate", async (FormulaSetService service, Guid id, VersionInput input, CancellationToken ct) =>
            Write(await service.DeactivateAsync(id, input.ExpectedVersion, ct)));
        sets.MapPost("/preview", async (FormulaSetService service, PreviewInput input, CancellationToken ct) =>
        {
            var program = Parse(input.Program);
            var result = await service.PreviewAsync(program, Values(input.Inputs), ct);
            if (result.Value is not { } preview) return Error(result.Code);
            return Results.Ok(new
            {
                results = preview.Results.Select(x => new { x.Identifier, x.Label, value = FormulaNumber.Text(x.Value) }),
                items = preview.Items.Select(x => new { x.Identifier, x.Target, quantity = FormulaNumber.Text(x.Quantity) })
            });
        });
    }

    public static void MapForOrder(IEndpointRouteBuilder endpoints)
    {
        var sets = endpoints.MapGroup("/candidate/reference/formula-sets").WithMetadata(new RequestSizeLimitAttribute(64 * 1024))
            .AddEndpointFilter(HandleFormulaErrors);
        sets.MapGet("", async (FormulaSetService service, string? q, string? cursor, CancellationToken ct) =>
        {
            var result = await service.SearchAsync(q, cursor, ct, forOrder: true);
            return result.Value is { } page ? Results.Ok(new
            {
                items = page.Items.Select(x => new { reference = new { id = x.Id }, displayName = x.Name, x.Code }),
                page.NextCursor
            }) : Error(result.Code);
        });
        sets.MapGet("/{id:guid}", async (FormulaSetService service, Guid id, CancellationToken ct) =>
        {
            var result = await service.ReadForOrderAsync(id, ct);
            return result.Value is { } definition ? Results.Ok(new
            {
                definition.Id, definition.Version, variables = definition.Variables.Select(VariableView)
            }) : Error(result.Code);
        });
        sets.MapPost("/{id:guid}/preview", (FormulaSetService service, Guid id, OrderPreviewInput input, CancellationToken ct) =>
            OrderPreviewAsync(service, id, input, false, ct));
        sets.MapPost("/{id:guid}/confirm", (FormulaSetService service, Guid id, OrderPreviewInput input, CancellationToken ct) =>
            OrderPreviewAsync(service, id, input, true, ct));
    }

    private static async Task<IResult> OrderPreviewAsync(FormulaSetService service, Guid id, OrderPreviewInput input, bool confirm, CancellationToken ct)
    {
        if (confirm && input.PreviewId is not { Length: 64 }) return Error(MasterResultCode.InvalidInput);
        var result = await service.PreviewForOrderAsync(id, input.ExpectedVersion, Values(input.Inputs),
            confirm ? input.PreviewId : null, ct);
        if (result.Value is not { } preview) return Error(result.Code);
        return Results.Ok(new
        {
            preview.CompanyId, preview.ActorId, preview.PreviewId,
            items = preview.Items.Select(x => new
            {
                x.Target, quantity = FormulaNumber.Text(x.Quantity),
                lines = confirm ? x.Lines.Select(line => new
                {
                    product = new { reference = new ResourceRef(preview.CompanyId, "Product", line.ProductId),
                        displayName = line.Label, line.Code, kind = "Good", line.Uom },
                    quantity = FormulaNumber.Text(line.Quantity)
                }) : null
            })
        });
    }

    private static async ValueTask<object?> HandleFormulaErrors(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        try { return await next(context); }
        catch (FormulaException ex) { return Results.BadRequest(new { ex.Code, ex.Identifier, ex.Position }); }
    }

    private static VariableInput VariableView(FormulaVariable x) => new(x.Identifier, x.Label, x.UnitLabel,
        x.DefaultValue is { } value ? FormulaNumber.Text(value) : null);

    private static KeyValuePair<string, decimal>[] Values(ValueInput[]? inputs)
    {
        if (inputs is not { Length: <= FormulaProgram.RowLimit }) throw new FormulaException("InvalidInput");
        return inputs.Select(x => x?.Identifier is { Length: > 0 and <= FormulaProgram.IdentifierLimit } &&
            FormulaNumber.TryParse(x.Value, out var value)
            ? KeyValuePair.Create(x.Identifier, value) : throw new FormulaException("InvalidInput", x?.Identifier)).ToArray();
    }

    private static FormulaProgram Parse(ProgramInput? input)
    {
        if (input?.Variables is not { Length: <= FormulaProgram.RowLimit } ||
            input.Formulas is not { Length: > 0 and <= FormulaProgram.RowLimit }) throw new FormulaException("InvalidDefinition");
        var variables = input.Variables.Select(x => x is null ? throw new FormulaException("InvalidDefinition") :
            new FormulaVariable(x.Identifier, x.Label, x.UnitLabel, x.DefaultValue is null ? null :
                FormulaNumber.TryParse(x.DefaultValue, out var value) ? value : throw new FormulaException("InvalidDefault", x.Identifier)));
        return new(variables.ToArray(), input.Formulas);
    }

    private static async Task<IResult> SaveAsync(FormulaSetService service, Guid? id, SetInput input, CancellationToken ct) =>
        Write(await service.SaveAsync(id, input.ExpectedVersion,
            new(input.Code, input.Name, input.Description, Parse(input.Program)), ct));

    private static IResult Reply<T>(MasterResult<T> result) => result.Value is { } value ? Results.Ok(value) : Error(result.Code);

    private static IResult Write(MasterResult<FormulaWriteResult> result) => result.Value?.Code switch
    {
        FormulaWriteCode.Success => Results.Ok(new { result.Value.Id }),
        FormulaWriteCode.NotFound => Error(MasterResultCode.NotFound),
        FormulaWriteCode.StaleConflict => Error(MasterResultCode.StaleConflict),
        FormulaWriteCode.DuplicateCode => Results.Conflict(new { code = "DuplicateCode" }),
        _ => Error(result.Code)
    };

    private static IResult Error(MasterResultCode code) => Results.Json(new { code = code.ToString() }, statusCode: code switch
    {
        MasterResultCode.ContextUnavailable => 401,
        MasterResultCode.Forbidden => 403,
        MasterResultCode.NotFound => 404,
        MasterResultCode.StaleConflict => 409,
        _ => 400
    });
}
