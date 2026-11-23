using CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

namespace CoinBucket.Modules.PublicApi.UnitTests;

/// <summary>The v1 wire-name mapping (API-001): Trading's lowercase names → Binance-convention names.</summary>
public class V1MappingTests
{
    [Theory]
    [InlineData("new", "NEW")]
    [InlineData("partiallyFilled", "PARTIALLY_FILLED")]
    [InlineData("filled", "FILLED")]
    [InlineData("canceled", "CANCELED")]
    [InlineData("rejected", "REJECTED")]
    [InlineData("expired", "EXPIRED")]
    [InlineData("pendingTrigger", "PENDING_TRIGGER")]
    public void OrderStatus_maps_trading_names_to_binance_names(string wire, string expected) =>
        V1Mapping.OrderStatus(wire).ShouldBe(expected);

    [Theory]
    [InlineData("limit", "LIMIT")]
    [InlineData("market", "MARKET")]
    [InlineData("stopLimit", "STOP_LIMIT")]
    public void OrderType_maps_trading_names_to_binance_names(string wire, string expected) =>
        V1Mapping.OrderType(wire).ShouldBe(expected);

    [Theory]
    [InlineData("buy", false)] // buy aggressor → the buyer is the taker
    [InlineData("sell", true)] // sell aggressor → the buyer is the maker
    public void IsBuyerMaker_marks_a_sell_aggressor_as_buyer_is_maker(string aggressorSide, bool expected) =>
        V1Mapping.IsBuyerMaker(aggressorSide).ShouldBe(expected);

    [Theory]
    [InlineData("buy", true, true)] // maker on the buy side → the buyer (me) is the maker
    [InlineData("sell", true, false)] // maker on the sell side → the buyer is the taker
    [InlineData("buy", false, false)] // taker buying → the buyer (me) is not the maker
    [InlineData("sell", false, true)] // taker selling → the counterparty buyer is the maker
    public void IsBuyerMakerFromPerspective_combines_role_and_side(string mySide, bool iAmMaker, bool expected) =>
        V1Mapping.IsBuyerMakerFromPerspective(mySide, iAmMaker).ShouldBe(expected);
}

/// <summary>POST /api/v1/order request normalization (API-001).</summary>
public class V1PlaceOrderMappingTests
{
    [Fact]
    public void Binance_request_maps_onto_the_trading_wire_names()
    {
        var command = V1PlaceOrderEndpoint.Map(
            Guid.NewGuid(),
            new V1PlaceOrderEndpoint.PlaceOrderRequest(
                Symbol: "BTCUSDT",
                Side: "BUY",
                Type: "STOP_LIMIT",
                Quantity: "0.001",
                Price: "60000",
                StopPrice: "59000",
                TimeInForce: "GTC",
                NewClientOrderId: "bot-1"
            )
        );

        command.ShouldNotBeNull();
        command.Pair.ShouldBe("BTCUSDT");
        command.Side.ShouldBe("buy");
        command.Type.ShouldBe("stopLimit");
        command.TimeInForce.ShouldBe("gtc");
        command.Quantity.ShouldBe("0.001");
        command.Price.ShouldBe("60000");
        command.StopPrice.ShouldBe("59000");
        command.ClientOrderId.ShouldBe("bot-1");
    }

    [Fact]
    public void Limit_without_timeInForce_defaults_to_gtc_and_market_drops_it()
    {
        var limit = V1PlaceOrderEndpoint.Map(
            Guid.NewGuid(),
            new V1PlaceOrderEndpoint.PlaceOrderRequest("ETHUSDT", "SELL", "LIMIT", "0.5", null, null, null, null)
        );
        limit!.TimeInForce.ShouldBe("gtc");

        var market = V1PlaceOrderEndpoint.Map(
            Guid.NewGuid(),
            new V1PlaceOrderEndpoint.PlaceOrderRequest("ETHUSDT", "BUY", "MARKET", "0.5", null, null, null, null)
        );
        market!.TimeInForce.ShouldBeNull("market orders take no timeInForce (Trading rejects it)");
    }

    [Theory]
    [InlineData(null, "BUY", "LIMIT", "1")] // missing symbol
    [InlineData("BTCUSDT", "LONG", "LIMIT", "1")] // bad side
    [InlineData("BTCUSDT", "BUY", "TWAP", "1")] // bad type
    [InlineData("BTCUSDT", "BUY", "LIMIT", null)] // missing quantity
    [InlineData("BTCUSDT", "BUY", "LIMIT", "1", "GTX")] // bad timeInForce
    public void Invalid_requests_map_to_null_so_the_endpoint_returns_400(
        string? symbol,
        string side,
        string type,
        string? quantity,
        string timeInForce = "GTC"
    )
    {
        V1PlaceOrderEndpoint
            .Map(
                Guid.NewGuid(),
                new V1PlaceOrderEndpoint.PlaceOrderRequest(symbol, side, type, quantity, null, null, timeInForce, null)
            )
            .ShouldBeNull();
    }
}
