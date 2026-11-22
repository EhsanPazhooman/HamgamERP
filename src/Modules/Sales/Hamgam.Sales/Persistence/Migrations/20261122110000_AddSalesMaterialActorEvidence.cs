using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace Hamgam.Sales.Persistence.Migrations;

public partial class AddSalesMaterialActorEvidence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<byte[]>(name:"Actor",schema:"sales",table:"SalesMaterialRequests",type:"varbinary(258)",nullable:true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new System.NotSupportedException("Actor evidence must not be discarded.");
    }
}
