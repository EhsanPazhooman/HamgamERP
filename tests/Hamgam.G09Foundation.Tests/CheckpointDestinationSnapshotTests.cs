using Hamgam.Application.Fulfillment;
using Hamgam.Fulfillment.Domain;
using System.Text;
using Xunit;

public class CheckpointDestinationSnapshotTests
{
    [Fact]
    public async Task TypedSnapshotMustContainBothValues()
    {
        var owner=new CheckpointDestinationSnapshot();
        var destination=CheckpointDestinationSnapshot.Create("Customer delivery", "Tehran", "Example street, 10");
        Assert.True(await owner.IsCompleteAsync(destination,CancellationToken.None));
        Assert.Throws<ArgumentException>(()=>CheckpointDestinationSnapshot.Create(" ","locality","address"));
        Assert.Throws<ArgumentException>(()=>CheckpointDestinationSnapshot.Create("context"," ","address"));
        Assert.Throws<ArgumentException>(()=>CheckpointDestinationSnapshot.Create("context","locality"," "));
        var opaque=new FulfillmentDestination(Encoding.UTF8.GetBytes("context"),Encoding.UTF8.GetBytes("address"));
        Assert.False(await owner.IsCompleteAsync(opaque,CancellationToken.None));
    }
}
