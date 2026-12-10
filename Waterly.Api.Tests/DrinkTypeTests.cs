using System.Net;
using System.Net.Http.Json;
using Waterly.Api.DTOs.Hydration;
using Waterly.Api.Models;
using Waterly.Api.Tests.Infrastructure;

namespace Waterly.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class DrinkTypeTests(DatabaseFixture database) : IDisposable
{
    private readonly WaterlyApiFactory _factory = new(database);

    [Theory]
    [InlineData(DrinkType.Water, 250, 250)]
    [InlineData(DrinkType.Coffee, 200, 160)]
    [InlineData(DrinkType.Tea, 250, 225)]
    [InlineData(DrinkType.Juice, 330, 281)]
    [InlineData(DrinkType.Soda, 10, 8)]
    public void HydrationMl_UsesTheDrinkFactor(DrinkType type, int volume, int expected) =>
        Assert.Equal(expected, DrinkCatalog.HydrationMl(type, volume));

    [Fact]
    public void EveryDrinkType_HasAPositiveFactor() =>
        Assert.All(Enum.GetValues<DrinkType>(), t => Assert.InRange(DrinkCatalog.HydrationFactor(t), 0.5, 1.0));

    [Fact]
    public async Task OldClients_WithoutDrinkType_StoreWater()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/hydration/intakes", new { amountMl = 300, clientEventId = Guid.NewGuid() });

        var intake = (await WaterlyApiFactory.ReadAsync<IntakeResultResponse>(response)).Data!.Intake;
        Assert.Equal(DrinkType.Water, intake.DrinkType);
        Assert.Equal(300, intake.VolumeMl);
        Assert.Equal(300, intake.AmountMl);
    }

    [Fact]
    public async Task Coffee_CountsOnlyItsWaterEffect_TowardTheGoal()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/hydration/intakes",
            new { amountMl = 200, drinkType = "Coffee", clientEventId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = (await WaterlyApiFactory.ReadAsync<IntakeResultResponse>(response)).Data!;
        Assert.Equal(DrinkType.Coffee, result.Intake.DrinkType);
        Assert.Equal(200, result.Intake.VolumeMl);
        Assert.Equal(160, result.Intake.AmountMl);
        Assert.Equal(160, result.Progress.ConsumedMl);
    }

    [Fact]
    public async Task Update_ChangesTheDrink_AndKeepsItWhenOmitted()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();
        var created = (await WaterlyApiFactory.ReadAsync<IntakeResultResponse>(await client.PostAsJsonAsync("/api/hydration/intakes",
            new { amountMl = 250, drinkType = "Tea", clientEventId = Guid.NewGuid() }))).Data!.Intake;

        var keep = await client.PutAsJsonAsync($"/api/hydration/intakes/{created.Id}",
            new { amountMl = 500, consumedAt = created.ConsumedAt });
        var kept = (await WaterlyApiFactory.ReadAsync<IntakeResultResponse>(keep)).Data!.Intake;
        Assert.Equal(DrinkType.Tea, kept.DrinkType);
        Assert.Equal(450, kept.AmountMl);

        var change = await client.PutAsJsonAsync($"/api/hydration/intakes/{created.Id}",
            new { amountMl = 500, drinkType = "Water", consumedAt = created.ConsumedAt });
        var changed = (await WaterlyApiFactory.ReadAsync<IntakeResultResponse>(change)).Data!.Intake;
        Assert.Equal(DrinkType.Water, changed.DrinkType);
        Assert.Equal(500, changed.AmountMl);
        Assert.Equal(500, changed.VolumeMl);
    }

    [Fact]
    public async Task UnknownDrinkType_IsRejected()
    {
        var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/hydration/intakes",
            new { amountMl = 200, drinkType = "Whisky", clientEventId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
