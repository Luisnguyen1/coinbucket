using System.Runtime.CompilerServices;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Agent;
using CoinBucket.Modules.Market.Application.Analysis;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class MarketAgentTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();

    [Fact]
    public async Task Run_streams_direct_answer_and_finishes_with_done()
    {
        var llm = new ScriptedLlm([
            [
                new LlmStreamUpdate.ModelStarted("model-a"),
                new LlmStreamUpdate.ContentDelta("Hello "),
                new LlmStreamUpdate.ContentDelta("there"),
                new LlmStreamUpdate.Completed("model-a", []),
            ],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("hi"));

        events.OfType<AgentStartedEvent>().Single().Authenticated.ShouldBeFalse();
        string.Concat(events.OfType<AgentDeltaEvent>().Select(e => e.Text)).ShouldBe("Hello there");
        var done = events.Last().ShouldBeOfType<AgentDoneEvent>();
        done.Model.ShouldBe("model-a");
        done.UsedFallback.ShouldBeFalse();
    }

    [Fact]
    public async Task Run_executes_requested_tool_and_feeds_result_back_to_model()
    {
        var llm = new ScriptedLlm([
            [
                new LlmStreamUpdate.ModelStarted("model-a"),
                new LlmStreamUpdate.Completed("model-a", [new LlmToolCall("call_1", "echo", """{"text":"btc"}""")]),
            ],
            [
                new LlmStreamUpdate.ModelStarted("model-a"),
                new LlmStreamUpdate.ContentDelta("BTC looks fine."),
                new LlmStreamUpdate.Completed("model-a", []),
            ],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("how is btc?"));

        var start = events.OfType<AgentToolStartEvent>().Single();
        start.Name.ShouldBe("echo");
        start.Label.ShouldBe("Echo btc");
        var end = events.OfType<AgentToolEndEvent>().Single();
        end.Ok.ShouldBeTrue();
        end.Coins.Single().Slug.ShouldBe("bitcoin");

        // Second turn received the assistant tool call and the tool result.
        var secondTurn = llm.Requests[1].Messages;
        secondTurn[^2].ToolCalls!.Single().Id.ShouldBe("call_1");
        secondTurn[^1].Role.ShouldBe("tool");
        secondTurn[^1].ToolCallId.ShouldBe("call_1");
        secondTurn[^1].Content!.ShouldContain("btc");

        var done = events.Last().ShouldBeOfType<AgentDoneEvent>();
        done.Coins.Single().Slug.ShouldBe("bitcoin");
    }

    [Fact]
    public async Task Run_reports_unknown_tool_to_the_model_instead_of_failing()
    {
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Completed("model-a", [new LlmToolCall("", "does_not_exist", "{}")])],
            [new LlmStreamUpdate.ContentDelta("Sorry."), new LlmStreamUpdate.Completed("model-a", [])],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("do something"));

        var end = events.OfType<AgentToolEndEvent>().Single();
        end.Ok.ShouldBeFalse();
        end.Id.ShouldBe("call_0_0");
        llm.Requests[1].Messages[^1].Content!.ShouldContain("does not exist");
        events.Last().ShouldBeOfType<AgentDoneEvent>();
    }

    [Fact]
    public async Task Run_hides_personal_tools_from_anonymous_users()
    {
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.ContentDelta("ok"), new LlmStreamUpdate.Completed("m", [])],
        ]);

        await RunAsync(llm, [new EchoTool(), new EchoTool("my_private", requiresUser: true)], Command("hi"));
        llm.Requests[0].Tools.Select(t => t.Name).ShouldBe(["echo"]);

        var signedIn = new ScriptedLlm([
            [new LlmStreamUpdate.ContentDelta("ok"), new LlmStreamUpdate.Completed("m", [])],
        ]);
        var events = await RunAsync(
            signedIn,
            [new EchoTool(), new EchoTool("my_private", requiresUser: true)],
            Command("hi") with
            {
                UserId = UserId,
            }
        );
        signedIn.Requests[0].Tools.Select(t => t.Name).ShouldBe(["echo", "my_private"], ignoreOrder: true);
        events.OfType<AgentStartedEvent>().Single().Authenticated.ShouldBeTrue();
    }

    [Fact]
    public async Task Run_emits_retry_when_a_model_fails_mid_stream()
    {
        var llm = new ScriptedLlm([
            [
                new LlmStreamUpdate.ModelStarted("model-a"),
                new LlmStreamUpdate.ContentDelta("partial"),
                new LlmStreamUpdate.ModelFailed("model-a", "http_429"),
                new LlmStreamUpdate.ModelStarted("model-b"),
                new LlmStreamUpdate.ContentDelta("full answer"),
                new LlmStreamUpdate.Completed("model-b", []),
            ],
        ]);

        var events = await RunAsync(llm, [], Command("hi"));

        events.OfType<AgentRetryEvent>().ShouldHaveSingleItem();
        events.OfType<AgentModelEvent>().Select(e => e.Model).ShouldBe(["model-a", "model-b"]);
        events.Last().ShouldBeOfType<AgentDoneEvent>().Model.ShouldBe("model-b");
    }

    [Fact]
    public async Task Run_falls_back_to_quantitative_analyst_when_no_model_is_available()
    {
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Unavailable("not_configured")],
        ]);
        var fallback = new FakeAnalyst();

        var events = await RunAsync(llm, [new EchoTool()], Command("phân tích bitcoin"), fallback);

        fallback.Received.ShouldNotBeNull();
        fallback.Received.Language.ShouldBe("vi");
        events.OfType<AgentDeltaEvent>().Single().Text.ShouldBe("Deterministic report");
        var done = events.Last().ShouldBeOfType<AgentDoneEvent>();
        done.UsedFallback.ShouldBeTrue();
        done.Model.ShouldBe("quantitative-fallback-engine");
    }

    [Fact]
    public async Task Run_caps_account_changes_per_request()
    {
        var calls = Enumerable
            .Range(0, MarketAgent.MaxMutationsPerRun + 1)
            .Select(i => new LlmToolCall($"c{i}", "change", $$"""{"n":{{i}}}"""))
            .ToList();
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Completed("m", calls)],
            [new LlmStreamUpdate.ContentDelta("done"), new LlmStreamUpdate.Completed("m", [])],
        ]);

        var events = await RunAsync(
            llm,
            [new EchoTool("change", requiresUser: true, mutates: true)],
            Command("change everything") with
            {
                UserId = UserId,
            }
        );

        events.OfType<AgentToolEndEvent>().Count().ShouldBe(MarketAgent.MaxMutationsPerRun);
        llm.Requests[1].Messages[^1].Content!.ShouldContain("account changes");
    }

    [Fact]
    public async Task Run_never_streams_tool_markup_and_runs_calls_written_as_text()
    {
        // A weak model "calls" a tool by writing markup into its answer, split across chunks.
        var llm = new ScriptedLlm([
            [
                new LlmStreamUpdate.ModelStarted("model-a"),
                new LlmStreamUpdate.ContentDelta("Let me check. <tool"),
                new LlmStreamUpdate.ContentDelta("_call>echo(text=\"btc\")</arg_value></tool_call>"),
                new LlmStreamUpdate.Completed("model-a", []),
            ],
            [new LlmStreamUpdate.ContentDelta("BTC is up."), new LlmStreamUpdate.Completed("model-a", [])],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("btc?"));

        var streamed = string.Concat(events.OfType<AgentDeltaEvent>().Select(e => e.Text));
        streamed.ShouldNotContain("<");
        streamed.ShouldNotContain("tool_call");
        events.OfType<AgentToolStartEvent>().Single().Label.ShouldBe("Echo btc");
        llm.Requests[1].Messages[^1].Role.ShouldBe("tool");
        events.Last().ShouldBeOfType<AgentDoneEvent>().UsedFallback.ShouldBeFalse();
    }

    [Fact]
    public async Task Run_answers_from_gathered_data_without_tools_when_the_model_only_emits_markup()
    {
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Completed("m", [new LlmToolCall("c1", "echo", """{"text":"btc"}""")])],
            // Unparseable markup instead of an answer.
            [
                new LlmStreamUpdate.ContentDelta("<tool_call>unknown_tool()</tool_call>"),
                new LlmStreamUpdate.Completed("m", []),
            ],
            [new LlmStreamUpdate.ContentDelta("Final answer."), new LlmStreamUpdate.Completed("m", [])],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("btc?"));

        // The synthesis turn has no tool schema and carries the tool data inline.
        var synthesis = llm.Requests[2];
        synthesis.Tools.ShouldBeEmpty();
        synthesis.Messages.ShouldAllBe(m => m.Role != "tool");
        synthesis.Messages[^1].Content!.ShouldContain("btc?");
        synthesis.Messages[^1].Content!.ShouldContain("\"echoed\"");
        string.Concat(events.OfType<AgentDeltaEvent>().Select(e => e.Text)).ShouldBe("Final answer.");
        events.Last().ShouldBeOfType<AgentDoneEvent>().UsedFallback.ShouldBeFalse();
    }

    [Fact]
    public async Task Run_blocks_repeated_calls_and_then_forces_an_answer()
    {
        var same = new LlmToolCall("c1", "echo", """{"text":"btc"}""");
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Completed("m", [same])],
            [new LlmStreamUpdate.Completed("m", [same with { Id = "c2", ArgumentsJson = """{ "text": "BTC" }""" }])],
            [new LlmStreamUpdate.ContentDelta("Answer."), new LlmStreamUpdate.Completed("m", [])],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("btc?"));

        events.OfType<AgentToolStartEvent>().ShouldHaveSingleItem();
        llm.Requests[2].Tools.ShouldBeEmpty();
        events.Last().ShouldBeOfType<AgentDoneEvent>();
    }

    [Fact]
    public async Task Run_writes_a_digest_of_tool_results_when_no_model_can_answer()
    {
        var llm = new ScriptedLlm([
            [new LlmStreamUpdate.Completed("m", [new LlmToolCall("c1", "echo", """{"text":"btc"}""")])],
            [new LlmStreamUpdate.Unavailable("rate_limited")],
        ]);

        var events = await RunAsync(llm, [new EchoTool()], Command("btc?"));

        var text = string.Concat(events.OfType<AgentDeltaEvent>().Select(e => e.Text));
        text.ShouldContain("Echo btc");
        text.ShouldContain("Bitcoin (BTC)");
        events.Last().ShouldBeOfType<AgentDoneEvent>().UsedFallback.ShouldBeTrue();
    }

    [Theory]
    [InlineData("RSI < 30 and price > $1", "RSI < 30 and price > $1", false)]
    [InlineData("See [the screener](/screener).", "See [the screener](/screener).", false)]
    [InlineData("Answer.\n<function=echo>{\"text\":\"x\"}</function>", "Answer.\n", true)]
    [InlineData("<|tool_call_start|>[echo()]", "", true)]
    public void ToolMarkupFilter_keeps_prose_and_swallows_markup(string input, string visible, bool markup)
    {
        var filter = new ToolMarkupFilter();
        // Feed one character at a time: markers must be caught across chunk boundaries.
        var shown = string.Concat(input.Select(c => filter.Push(c.ToString()))) + filter.Flush();
        shown.ShouldBe(visible);
        filter.SawMarkup.ShouldBe(markup);
    }

    [Theory]
    [InlineData("""<tool_call>{"name":"echo","arguments":{"text":"x"}}</tool_call>""", """{"text":"x"}""")]
    [InlineData("""<function=echo>{"text":"x"}</function>""", """{"text":"x"}""")]
    [InlineData("""<tool_call>echo()</arg_value></tool_call>""", "{}")]
    [InlineData("""<tool_call>echo(text="x", limit=3)</tool_call>""", """{"text":"x","limit":3}""")]
    public void ToolMarkupFilter_recovers_calls_to_known_tools(string markup, string expectedArgs)
    {
        ToolMarkupFilter.TryParseToolCalls(markup, new HashSet<string>(["echo"]), 0, out var calls).ShouldBeTrue();
        var call = calls.ShouldHaveSingleItem();
        call.Name.ShouldBe("echo");
        JsonDocument.Parse(call.ArgumentsJson).RootElement.GetRawText().ShouldBe(expectedArgs);
        ToolMarkupFilter
            .TryParseToolCalls("<tool_call>rm_rf()</tool_call>", new HashSet<string>(["echo"]), 0, out _)
            .ShouldBeFalse();
    }

    [Fact]
    public void ResolveLanguage_prefers_vietnamese_text_over_ui_setting()
    {
        MarketAgent.ResolveLanguage(Command("giá bitcoin hôm nay thế nào?") with { Language = "en" }).ShouldBe("vi");
        MarketAgent.ResolveLanguage(Command("price of bitcoin?") with { Language = "en" }).ShouldBe("en");
        MarketAgent.ResolveLanguage(Command("price of bitcoin?") with { Language = "vi" }).ShouldBe("vi");
    }

    [Fact]
    public void Validator_requires_last_message_from_user_and_valid_options()
    {
        var validator = new RunMarketAgentValidator();
        validator.Validate(Command("hi")).IsValid.ShouldBeTrue();
        validator
            .Validate(Command("hi") with { Messages = [new("user", "hi"), new("assistant", "hello")] })
            .IsValid.ShouldBeFalse();
        validator.Validate(Command("hi") with { Interval = "5m" }).IsValid.ShouldBeFalse();
        validator.Validate(Command("hi") with { FocusSlugs = ["Bitcoin!"] }).IsValid.ShouldBeFalse();
        validator.Validate(Command(new string('x', 4001))).IsValid.ShouldBeFalse();
        validator
            .Validate(
                Command("hi") with
                {
                    Messages = [new("user", "q"), new("assistant", new string('x', 9000)), new("user", "more")],
                }
            )
            .IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AgentArgs_tolerates_numbers_as_strings_and_csv_lists()
    {
        var args = AgentArgs.Parse("""{"amount":"1,250.5","limit":3,"coins":"btc, eth","flag":true}""");
        args.Decimal("amount").ShouldBe(1250.5m);
        args.Int("limit").ShouldBe(3);
        args.StringList("coins").ShouldBe(["btc", "eth"]);
        args.String("missing").ShouldBeNull();
        AgentArgs.Parse("not json").String("x").ShouldBeNull();
    }

    private static RunMarketAgentCommand Command(string prompt) =>
        new(null, [new AgentChatMessage("user", prompt)], Language: "en");

    private static async Task<List<AgentEvent>> RunAsync(
        ScriptedLlm llm,
        IEnumerable<IAgentTool> tools,
        RunMarketAgentCommand command,
        FakeAnalyst? fallback = null
    )
    {
        var agent = new MarketAgent(
            llm,
            tools,
            fallback ?? new FakeAnalyst(),
            TimeProvider.System,
            NullLogger<MarketAgent>.Instance
        );

        var events = new List<AgentEvent>();
        await foreach (var e in agent.RunAsync(command, TestContext.Current.CancellationToken))
        {
            events.Add(e);
        }

        return events;
    }

    private sealed class ScriptedLlm(IReadOnlyList<IReadOnlyList<LlmStreamUpdate>> turns) : IOpenRouterClient
    {
        private int _turn;

        public List<LlmChatRequest> Requests { get; } = [];

        public IReadOnlyList<AiModelOptionDto> GetConfiguredModels() => [];

        public Task<Result<OpenRouterChatCompletion>> CompleteChatAsync(
            IReadOnlyList<AiChatMessageDto> messages,
            string? preferredModel,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public async IAsyncEnumerable<LlmStreamUpdate> StreamChatAsync(
            LlmChatRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken
        )
        {
            // Snapshot: the agent keeps appending to the same transcript list.
            Requests.Add(request with { Messages = [.. request.Messages] });
            var updates = _turn < turns.Count ? turns[_turn] : [new LlmStreamUpdate.Unavailable("script_exhausted")];
            _turn++;
            foreach (var update in updates)
            {
                await Task.Yield();
                yield return update;
            }
        }
    }

    private sealed class EchoTool(string name = "echo", bool requiresUser = false, bool mutates = false) : IAgentTool
    {
        public bool Mutates => mutates;

        public string Name => name;

        public string Description => "Echoes text.";

        public JsonElement Parameters => AgentJson.EmptySchema;

        public bool RequiresUser => requiresUser;

        public string Describe(AgentArgs args, string language) => $"Echo {args.String("text")}";

        public Task<AgentToolResult> ExecuteAsync(
            AgentArgs args,
            AgentToolContext context,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                AgentToolResult.Success(
                    new { echoed = args.String("text") },
                    "echoed",
                    [new AgentCoinCard("bitcoin", "BTC", "Bitcoin", null, 100m, 1m)]
                )
            );
    }

    private sealed class FakeAnalyst : ICommandHandler<AnalyzeWithAiCommand, AiAnalysisChatResponseDto>
    {
        public AnalyzeWithAiCommand? Received { get; private set; }

        public Task<Result<AiAnalysisChatResponseDto>> Handle(
            AnalyzeWithAiCommand command,
            CancellationToken cancellationToken
        )
        {
            Received = command;
            return Task.FromResult(
                Result.Success(
                    new AiAnalysisChatResponseDto(
                        "Deterministic report",
                        "quantitative-fallback-engine",
                        true,
                        command.Methodology,
                        [],
                        [],
                        ["next?"],
                        DateTimeOffset.UtcNow
                    )
                )
            );
        }
    }
}
