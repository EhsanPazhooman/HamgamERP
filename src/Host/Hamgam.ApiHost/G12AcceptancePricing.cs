using System.Globalization;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Domain;

namespace Hamgam.ApiHost.G12;

public sealed record ReviewLinePrice(string LineId,string UnitPrice);
public sealed record AcceptancePriceRequest(ReviewLinePrice[] Lines,string Discount)
{
    public AcceptancePricing Parse() => Lines is null || Lines.Any(l=>l is null) ? throw new ArgumentException("Missing reviewed lines.") : new(Lines.Select(l=>new AcceptedLinePrice(l.LineId,ExactDecimal(l.UnitPrice))).ToArray(),ExactDecimal(Discount));
    private static decimal ExactDecimal(string value)
    {
        if (value is null || !decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount) || amount<0)
            throw new ArgumentException("Invalid monetary value.");
        var canonical=value.TrimStart('0');
        if(canonical.Contains('.'))canonical=canonical.TrimEnd('0').TrimEnd('.');
        if(canonical.StartsWith('.'))canonical="0"+canonical;
        if(canonical.Length==0)canonical="0";
        if(canonical!=Amount(amount))throw new ArgumentException("Monetary value is not exact.");
        return amount;
    }
    public static string Amount(decimal value)=>value.ToString("0.############################",CultureInfo.InvariantCulture);
}
public static class G12AcceptancePricing
{
    public static object? Accepted(CustomerOrder order)
    {
        if(order.Pricing is not { } pricing)return null;
        var totals=pricing.Totals(order.Lines);
        return new {lines=pricing.PricedLines(order.Lines).Select(l=>new {lineId=l.Id.Value,unitPrice=AcceptancePriceRequest.Amount(l.Price!.Amount),lineAmount=SalesOrderAmounts.Line(l)!.Amount}),grossTotal=totals.Gross.Amount,discount=totals.Discount.Amount,netTotal=totals.Net.Amount,currency="IRR"};
    }
    public static async Task<IResult> QuoteAsync(HttpContext http,string id,CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        var services=http.RequestServices;
        var context=await (services.GetService<IEffectiveContextAccessor>()?.GetAsync(ct) ?? ValueTask.FromResult<Hamgam.Application.Security.IEffectiveContext?>(null));
        if(context?.Actor is null || context.Company is null)return Results.Unauthorized();
        var auth=services.GetService<ISalesOrderActionAuthorizer>();
        if(auth is null || !await auth.CanAcceptAsync(context,ct))return Results.StatusCode(403);
        try {
            var reader=services.GetRequiredService<IVersionedCustomerOrderReader>();
            var found=await reader.FindAsync(context.Company,new(id),ct);
            if(found is null || found.Order.Company!=context.Company || found.Order.Id.Value!=id)return Results.NotFound();
            if(found.Order.State!=CustomerOrderState.Open)return Results.Conflict(new {code="BusinessPrecondition"});
            var products=services.GetRequiredService<IProductStore>();var priced=new List<DerivedSalesOrderLine>();var items=new List<object>();
            foreach(var line in found.Order.Lines){
                var product=await products.FindAsync(context.Company,new ProductId(line.Product.Value),ct);
                var price=product is {Kind:ProductKind.Good} && product.Company==context.Company && product.Id.Value==line.Product.Value && Hamgam.Product.Domain.Product.IsValidSalesPrice(product.SalesUnitPrice)?product.SalesUnitPrice:null;
                var material=new DerivedSalesOrderLine(new(line.Id.Value),line.Id,line.Product,line.Quantity,price);priced.Add(material);
                items.Add(new {lineId=line.Id.Value,productId=line.Product.Value,productName=product?.DisplayName,quantity=AcceptancePriceRequest.Amount(line.Quantity.Amount),uom=line.Quantity.Uom.Value,unitPrice=price is null?null:AcceptancePriceRequest.Amount(price.Amount),lineAmount=SalesOrderAmounts.Line(material)?.Amount});
            }
            return Results.Ok(new {companyId=context.Company.Value,orderId=id,version=found.Version.OpaqueValue,lines=items,grossTotal=SalesOrderAmounts.Total(priced)?.Amount,currency="IRR"});
        }catch(ArgumentException){return Results.BadRequest(new {code="InvalidInput"});}catch(OperationCanceledException){throw;}catch(Exception){return Results.StatusCode(503);}
    }
}
