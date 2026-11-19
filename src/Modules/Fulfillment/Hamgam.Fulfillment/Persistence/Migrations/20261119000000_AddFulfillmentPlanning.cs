using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Hamgam.Fulfillment.Persistence.Migrations;

public partial class AddFulfillmentPlanning : Migration
{
    protected override void Up(MigrationBuilder b)
    {
        b.EnsureSchema("fulfillment");
        b.CreateTable("PlanningSourceLocks",schema:"fulfillment",columns:t=>new {
            Company=t.Column<byte[]>(type:"varbinary(258)",nullable:false),SalesOrderId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Revision=t.Column<long>(type:"bigint",nullable:false)
        },constraints:t=>t.PrimaryKey("PK_PlanningSourceLocks",x=>new { x.Company,x.SalesOrderId }));
        b.CreateTable("Fulfillments",schema:"fulfillment",columns:t=>new {
            Id=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Company=t.Column<byte[]>(type:"varbinary(258)",nullable:false),SalesOrderId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),
            Number=t.Column<string>(type:"nvarchar(max)",nullable:false),NumberKeyHash=t.Column<byte[]>(type:"binary(32)",nullable:false),WarehouseId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),
            State=t.Column<int>(type:"int",nullable:false),DestinationContext=t.Column<byte[]>(type:"varbinary(max)",nullable:true),Destination=t.Column<byte[]>(type:"varbinary(max)",nullable:true),Version=t.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:t=> { t.PrimaryKey("PK_Fulfillments",x=>x.Id); t.CheckConstraint("CK_Fulfillments_State","[State] IN (0,1,2,3)"); });
        b.CreateTable("FulfillmentLines",schema:"fulfillment",columns:t=>new {
            FulfillmentId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Id=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Position=t.Column<int>(type:"int",nullable:false),
            SalesLineId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),QuantityBits=t.Column<byte[]>(type:"binary(16)",nullable:false),Uom=t.Column<byte[]>(type:"varbinary(258)",nullable:false)
        },constraints:t=> { t.PrimaryKey("PK_FulfillmentLines",x=>new { x.FulfillmentId,x.Id }); t.ForeignKey("FK_FulfillmentLines_Fulfillments_FulfillmentId",x=>x.FulfillmentId,"Fulfillments",principalSchema:"fulfillment",principalColumn:"Id",onDelete:ReferentialAction.Restrict); });
        b.CreateTable("WarehouseHistory",schema:"fulfillment",columns:t=>new {
            FulfillmentId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Position=t.Column<int>(type:"int",nullable:false),Previous=t.Column<byte[]>(type:"varbinary(258)",nullable:false),
            Current=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Actor=t.Column<byte[]>(type:"varbinary(258)",nullable:false),At=t.Column<DateTimeOffset>(type:"datetimeoffset",nullable:false)
        },constraints:t=> { t.PrimaryKey("PK_WarehouseHistory",x=>new { x.FulfillmentId,x.Position }); t.ForeignKey("FK_WarehouseHistory_Fulfillments_FulfillmentId",x=>x.FulfillmentId,"Fulfillments",principalSchema:"fulfillment",principalColumn:"Id",onDelete:ReferentialAction.Restrict); });
        b.CreateTable("DestinationHistory",schema:"fulfillment",columns:t=>new {
            FulfillmentId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Position=t.Column<int>(type:"int",nullable:false),PreviousContext=t.Column<byte[]>(type:"varbinary(max)",nullable:true),
            PreviousAddress=t.Column<byte[]>(type:"varbinary(max)",nullable:true),CurrentContext=t.Column<byte[]>(type:"varbinary(max)",nullable:false),CurrentAddress=t.Column<byte[]>(type:"varbinary(max)",nullable:false),Actor=t.Column<byte[]>(type:"varbinary(258)",nullable:false),At=t.Column<DateTimeOffset>(type:"datetimeoffset",nullable:false)
        },constraints:t=> { t.PrimaryKey("PK_DestinationHistory",x=>new { x.FulfillmentId,x.Position }); t.ForeignKey("FK_DestinationHistory_Fulfillments_FulfillmentId",x=>x.FulfillmentId,"Fulfillments",principalSchema:"fulfillment",principalColumn:"Id",onDelete:ReferentialAction.Restrict); });
        b.CreateTable("CancellationFacts",schema:"fulfillment",columns:t=>new {
            FulfillmentId=t.Column<byte[]>(type:"varbinary(258)",nullable:false),Actor=t.Column<byte[]>(type:"varbinary(258)",nullable:false),At=t.Column<DateTimeOffset>(type:"datetimeoffset",nullable:false),Reason=t.Column<string>(type:"nvarchar(max)",nullable:false)
        },constraints:t=> { t.PrimaryKey("PK_CancellationFacts",x=>x.FulfillmentId); t.ForeignKey("FK_CancellationFacts_Fulfillments_FulfillmentId",x=>x.FulfillmentId,"Fulfillments",principalSchema:"fulfillment",principalColumn:"Id",onDelete:ReferentialAction.Restrict); });
        b.CreateIndex("IX_Fulfillments_Company_NumberKeyHash","Fulfillments",new[] { "Company","NumberKeyHash" },schema:"fulfillment",unique:true);
        b.CreateIndex("IX_Fulfillments_Company_SalesOrderId","Fulfillments",new[] { "Company","SalesOrderId" },schema:"fulfillment");
        b.CreateIndex("IX_FulfillmentLines_FulfillmentId_SalesLineId","FulfillmentLines",new[] { "FulfillmentId","SalesLineId" },schema:"fulfillment",unique:true);
    }
    protected override void Down(MigrationBuilder b)
    {
        b.DropTable("CancellationFacts",schema:"fulfillment"); b.DropTable("DestinationHistory",schema:"fulfillment"); b.DropTable("WarehouseHistory",schema:"fulfillment"); b.DropTable("FulfillmentLines",schema:"fulfillment"); b.DropTable("PlanningSourceLocks",schema:"fulfillment"); b.DropTable("Fulfillments",schema:"fulfillment");
    }
}
