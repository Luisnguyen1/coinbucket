using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record GetAiModelsQuery : IQuery<IReadOnlyList<AiModelOptionDto>>;

internal sealed class GetAiModelsHandler(IOpenRouterClient openRouter)
    : IQueryHandler<GetAiModelsQuery, IReadOnlyList<AiModelOptionDto>>
{
    public Task<Result<IReadOnlyList<AiModelOptionDto>>> Handle(
        GetAiModelsQuery query,
        CancellationToken cancellationToken
    ) => Task.FromResult(Result.Success(openRouter.GetConfiguredModels()));
}

public sealed record AnalyzeWithAiCommand(
    IReadOnlyList<AiChatMessageDto> Messages,
    IReadOnlyList<string>? FocusSlugs = null,
    string Methodology = "comprehensive",
    string Language = "vi",
    string Interval = "1h",
    string? Model = null,
    bool DeterministicOnly = false
) : ICommand<AiAnalysisChatResponseDto>;

internal sealed class AnalyzeWithAiValidator : AbstractValidator<AnalyzeWithAiCommand>
{
    private static readonly string[] AllowedRoles = ["user", "assistant"];
    private static readonly string[] AllowedMethodologies =
    [
        "comprehensive",
        "technical",
        "fundamental",
        "comparative",
        "outlook",
    ];
    private static readonly string[] AllowedLanguages = ["vi", "en"];

    public AnalyzeWithAiValidator()
    {
        RuleFor(c => c.Messages)
            .NotEmpty()
            .WithMessage("At least one chat message is required.")
            .Must(m => m.Count <= 20)
            .WithMessage("At most 20 messages per chat request.")
            .Must(m => m.Any(msg => string.Equals(msg.Role?.Trim(), "user", StringComparison.OrdinalIgnoreCase)))
            .WithMessage("At least one user message is required.");

        RuleForEach(c => c.Messages)
            .ChildRules(msg =>
            {
                msg.RuleFor(m => m.Role)
                    .NotEmpty()
                    .Must(r => AllowedRoles.Contains(r.Trim(), StringComparer.OrdinalIgnoreCase))
                    .WithMessage("Message role must be 'user' or 'assistant'.");
                msg.RuleFor(m => m.Content).NotEmpty();
                // Assistant reports are long; only user prompts are capped tightly.
                msg.RuleFor(m => m.Content)
                    .MaximumLength(4000)
                    .When(m => !string.Equals(m.Role?.Trim(), "assistant", StringComparison.OrdinalIgnoreCase));
                msg.RuleFor(m => m.Content)
                    .MaximumLength(24000)
                    .When(m => string.Equals(m.Role?.Trim(), "assistant", StringComparison.OrdinalIgnoreCase));
            });

        RuleFor(c => c.FocusSlugs)
            .Must(s => s is null || s.Count <= 4)
            .WithMessage("At most 4 focus coins may be selected.");

        RuleFor(c => c.Methodology)
            .NotEmpty()
            .Must(m => AllowedMethodologies.Contains(m.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Methodology must be one of: {string.Join(", ", AllowedMethodologies)}.");

        RuleFor(c => c.Language)
            .NotEmpty()
            .Must(l => AllowedLanguages.Contains(l.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage("Language must be 'vi' or 'en'.");

        RuleFor(c => c.Interval)
            .Must(i => CandleInterval.TryParse(i, out _))
            .WithMessage($"Interval must be one of: {string.Join(", ", CandleInterval.All.Select(i => i.Code))}.");
    }
}

internal sealed class AnalyzeWithAiHandler(
    IMarketDbContext db,
    ICandleReader candleReader,
    IFxService fx,
    IOpenRouterClient openRouter,
    TimeProvider timeProvider
) : ICommandHandler<AnalyzeWithAiCommand, AiAnalysisChatResponseDto>
{
    private const int AnalysisCandleLimit = 120;
    private const int MaxAnalyzedCoins = 4;

    private static readonly HashSet<string> AmbiguousShortSymbols = new(StringComparer.OrdinalIgnoreCase)
    {
        "AI",
        "ALL",
        "AND",
        "APT",
        "ARE",
        "BIT",
        "CAN",
        "CAT",
        "DAY",
        "FOR",
        "GAS",
        "GET",
        "HOT",
        "KEY",
        "LOW",
        "NEW",
        "NOT",
        "NOW",
        "ONE",
        "OUT",
        "PRO",
        "RUN",
        "SAY",
        "SEE",
        "SET",
        "SUN",
        "THE",
        "TON",
        "TOP",
        "TWO",
        "USE",
        "WIN",
        "YOU",
        "CHO",
        "HAI",
        "MOT",
        "NAY",
        "NAM",
        "SAU",
        "TAO",
        "VAN",
    };

    public async Task<Result<AiAnalysisChatResponseDto>> Handle(
        AnalyzeWithAiCommand command,
        CancellationToken cancellationToken
    )
    {
        var methodology = command.Methodology.Trim().ToLowerInvariant();
        var language = ResolveEffectiveLanguage(command.Language, command.Messages);
        CandleInterval.TryParse(command.Interval, out var interval);
        var now = timeProvider.GetUtcNow();

        var directory = await db
            .Coins.AsNoTracking()
            .OrderBy(c => c.Rank ?? int.MaxValue)
            .Select(c => new CoinDirectoryEntry(c.Id, c.Slug, c.Symbol, c.Name, c.Rank))
            .ToListAsync(cancellationToken);

        var targetSlugs = ResolveTargetSlugs(command.FocusSlugs, command.Messages, directory);

        var targetCoins =
            targetSlugs.Count == 0
                ? []
                : await db.Coins.AsNoTracking().Where(c => targetSlugs.Contains(c.Slug)).ToListAsync(cancellationToken);

        var coinMap = targetCoins.ToDictionary(c => c.Slug, StringComparer.Ordinal);
        var orderedCoins = targetSlugs.Where(coinMap.ContainsKey).Select(s => coinMap[s]).ToList();

        var analyzedCoins = new List<CoinAnalysisDto>(orderedCoins.Count);
        var candleBundles = new List<(string Slug, IReadOnlyList<Candle> Candles)>(orderedCoins.Count);

        foreach (var coin in orderedCoins)
        {
            var effectiveInterval = interval;
            var candles = await candleReader.GetCandlesAsync(
                coin.Id,
                effectiveInterval,
                AnalysisCandleLimit,
                cancellationToken
            );
            if (candles.Count < 35 && effectiveInterval != CandleInterval.OneHour)
            {
                var hourly = await candleReader.GetCandlesAsync(
                    coin.Id,
                    CandleInterval.OneHour,
                    AnalysisCandleLimit,
                    cancellationToken
                );
                if (hourly.Count > candles.Count)
                {
                    candles = hourly;
                    effectiveInterval = CandleInterval.OneHour;
                }
            }
            candleBundles.Add((coin.Slug, candles));
            analyzedCoins.Add(QuantitativeIndicators.Analyze(coin, candles, effectiveInterval.Code, "USD", 1m, now));
        }

        var correlationMatrix =
            candleBundles.Count >= 2 ? QuantitativeIndicators.ComputeCorrelationMatrix(candleBundles) : [];

        var marketSnapshot = await LoadMarketContextSnapshotAsync(cancellationToken);
        var vndRateResult = await fx.GetRateAsync("VND", cancellationToken);
        decimal? vndPerUsd = vndRateResult.IsSuccess ? vndRateResult.Value : null;

        var systemPrompt = BuildSystemPrompt(
            methodology,
            language,
            interval.Code,
            now,
            marketSnapshot,
            vndPerUsd,
            analyzedCoins,
            correlationMatrix
        );

        var chatMessages = new List<AiChatMessageDto>(command.Messages.Count + 1) { new("system", systemPrompt) };
        foreach (var msg in command.Messages)
        {
            chatMessages.Add(new AiChatMessageDto(msg.Role.Trim().ToLowerInvariant(), msg.Content.Trim()));
        }

        var aiResult = command.DeterministicOnly
            ? null
            : await openRouter.CompleteChatAsync(chatMessages, command.Model, cancellationToken);

        string reply;
        string modelUsed;
        bool usedFallback;

        if (aiResult is { IsSuccess: true } && !string.IsNullOrWhiteSpace(aiResult.Value.Content))
        {
            reply = aiResult.Value.Content;
            modelUsed = aiResult.Value.ModelUsed;
            usedFallback = false;
        }
        else
        {
            reply = BuildDeterministicFallbackReport(
                language,
                methodology,
                interval.Code,
                analyzedCoins,
                correlationMatrix,
                marketSnapshot,
                vndPerUsd
            );
            modelUsed = "quantitative-fallback-engine";
            usedFallback = true;
        }

        var suggestedPrompts = BuildSuggestedPrompts(language, analyzedCoins);

        return Result.Success(
            new AiAnalysisChatResponseDto(
                reply,
                modelUsed,
                usedFallback,
                methodology,
                analyzedCoins,
                correlationMatrix,
                suggestedPrompts,
                now
            )
        );
    }

    private static List<string> ResolveTargetSlugs(
        IReadOnlyList<string>? focusSlugs,
        IReadOnlyList<AiChatMessageDto> messages,
        IReadOnlyList<CoinDirectoryEntry> directory
    )
    {
        var knownSlugs = directory.Select(d => d.Slug).ToHashSet(StringComparer.Ordinal);
        var resolved = new List<string>(MaxAnalyzedCoins);

        void TryAddSlug(string slug)
        {
            if (resolved.Count < MaxAnalyzedCoins && knownSlugs.Contains(slug) && !resolved.Contains(slug))
            {
                resolved.Add(slug);
            }
        }

        if (focusSlugs is not null)
        {
            foreach (var raw in focusSlugs)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    TryAddSlug(raw.Trim().ToLowerInvariant());
                }
            }
        }

        var userMessages = messages
            .Where(m => string.Equals(m.Role?.Trim(), "user", StringComparison.OrdinalIgnoreCase))
            .Select(m => m.Content)
            .Reverse()
            .ToList();

        if (userMessages.Count > 0 && resolved.Count < MaxAnalyzedCoins)
        {
            DetectMentionsInText(userMessages[0], directory, TryAddSlug);

            // If latest turn was a follow-up without explicit ticker, check earlier user turns.
            if (resolved.Count == 0)
            {
                foreach (var earlier in userMessages.Skip(1))
                {
                    DetectMentionsInText(earlier, directory, TryAddSlug);
                    if (resolved.Count > 0)
                    {
                        break;
                    }
                }
            }
        }

        if (resolved.Count == 0)
        {
            TryAddSlug("bitcoin");
            TryAddSlug("ethereum");

            if (resolved.Count == 0)
            {
                foreach (var coin in directory.Take(2))
                {
                    TryAddSlug(coin.Slug);
                }
            }
        }

        return resolved;
    }

    private static void DetectMentionsInText(
        string text,
        IReadOnlyList<CoinDirectoryEntry> directory,
        Action<string> addSlug
    )
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Prefer explicit slug & name matches first, then symbol matches ordered by market-cap rank.
        foreach (var entry in directory)
        {
            var slugPattern = $@"(?<![a-z0-9-]){Regex.Escape(entry.Slug)}(?![a-z0-9-])";
            if (Regex.IsMatch(text, slugPattern, RegexOptions.IgnoreCase))
            {
                addSlug(entry.Slug);
                continue;
            }

            if (entry.Name.Length >= 3)
            {
                var namePattern = $@"(?<![a-z0-9]){Regex.Escape(entry.Name)}(?![a-z0-9])";
                if (Regex.IsMatch(text, namePattern, RegexOptions.IgnoreCase))
                {
                    addSlug(entry.Slug);
                }
            }
        }

        foreach (var entry in directory)
        {
            if (entry.Symbol.Length < 2)
            {
                continue;
            }

            var symbolPattern = $@"(?<![a-zA-Z0-9]){Regex.Escape(entry.Symbol)}(?![a-zA-Z0-9])";
            var options = AmbiguousShortSymbols.Contains(entry.Symbol) ? RegexOptions.None : RegexOptions.IgnoreCase;

            if (Regex.IsMatch(text, symbolPattern, options))
            {
                addSlug(entry.Slug);
            }
        }
    }

    private async Task<MarketContextSnapshot> LoadMarketContextSnapshotAsync(CancellationToken cancellationToken)
    {
        var coins = await db
            .Coins.AsNoTracking()
            .Select(c => new
            {
                c.Slug,
                c.Symbol,
                c.PriceUsd,
                c.Change24hPct,
                c.MarketCapUsd,
                c.Volume24hUsd,
            })
            .ToListAsync(cancellationToken);

        var totalMcap = coins.Sum(c => c.MarketCapUsd ?? 0m);
        var totalVol = coins.Sum(c => c.Volume24hUsd ?? 0m);
        var btcMcap = coins.FirstOrDefault(c => c.Slug == "bitcoin")?.MarketCapUsd;
        decimal? btcDom = btcMcap is { } btc && totalMcap > 0m ? Math.Round(btc / totalMcap * 100m, 2) : null;

        var liquidMovers = coins
            .Where(c => c.Change24hPct is not null && (c.Volume24hUsd ?? 0m) >= 1_000_000m)
            .ToList();
        if (liquidMovers.Count < 3)
        {
            liquidMovers = coins.Where(c => c.Change24hPct is not null).ToList();
        }

        var topGainers = liquidMovers
            .OrderByDescending(c => c.Change24hPct)
            .Take(3)
            .Select(c => new MoverSummary(c.Symbol, c.PriceUsd, c.Change24hPct!.Value))
            .ToList();

        var topLosers = liquidMovers
            .OrderBy(c => c.Change24hPct)
            .Take(3)
            .Select(c => new MoverSummary(c.Symbol, c.PriceUsd, c.Change24hPct!.Value))
            .ToList();

        return new MarketContextSnapshot(totalMcap, totalVol, btcDom, coins.Count, topGainers, topLosers);
    }

    private static string BuildSystemPrompt(
        string methodology,
        string language,
        string interval,
        DateTimeOffset now,
        MarketContextSnapshot market,
        decimal? vndPerUsd,
        IReadOnlyList<CoinAnalysisDto> coins,
        IReadOnlyList<CorrelationPairDto> correlationMatrix
    )
    {
        var sb = new StringBuilder();
        var isVi = language == "vi";

        if (isVi)
        {
            sb.AppendLine(
                "Bạn là Chuyên gia Phân tích Định lượng & Nghiên cứu Thị trường Crypto (Senior Crypto Quantitative & Fundamental Analyst) tại CoinBucket."
            );
            sb.AppendLine("Ngôn ngữ trả lời: Tiếng Việt chuyên nghiệp, sắc bén, trình bày bằng Markdown rõ ràng.");
            sb.AppendLine();
            sb.AppendLine("## Quy tắc Grounding & Kỷ luật dữ liệu (BẮT BUỘC)");
            sb.AppendLine(
                "1. MỌI nhận định định lượng, mức giá, chỉ số RSI, MACD, SMA, EMA, Bollinger, Hỗ trợ/Kháng cự, Biến động, Drawdown, Sharpe, Thanh khoản, FDV/MCap và Tương quan phải trích xuất CHÍNH XÁC từ dữ liệu thực tế bên dưới."
            );
            sb.AppendLine(
                "2. Nếu một chỉ báo có giá trị `N/A` hoặc `insufficient_data`, hãy nêu rõ là chưa đủ dữ liệu nến, TUYỆT ĐỐI KHÔNG tự bịa số liệu, tin tức on-chain hoặc sự kiện không có trong ngữ cảnh."
            );
            sb.AppendLine("3. Áp dụng đúng phương pháp luận được yêu cầu: " + GetMethodologyInstructionVi(methodology));
            sb.AppendLine(
                "4. Luôn có mục **Hướng phát triển & Kịch bản theo dõi** (Bull / Base / Bear) gắn với các mốc vô hiệu hóa (invalidation levels) và chỉ báo cần theo dõi."
            );
            sb.AppendLine(
                "5. Kết thúc bằng lưu ý ngắn gọn: Phân tích chỉ mang tính chất thông tin và nghiên cứu định lượng, KHÔNG phải lời khuyên đầu tư tài chính."
            );
        }
        else
        {
            sb.AppendLine("You are the Senior Crypto Quantitative & Fundamental Research Analyst at CoinBucket.");
            sb.AppendLine("Response language: Clear, institutional-grade English formatted in structured Markdown.");
            sb.AppendLine();
            sb.AppendLine("## Grounding & Analytical Discipline (MANDATORY)");
            sb.AppendLine(
                "1. Ground EVERY claim in the exact real-time metrics provided below (RSI-14, MACD, SMA7/25, EMA12/26, Bollinger Bands, Support/Resistance, Volatility, Max Drawdown, Sharpe-like ratio, Liquidity Vol/MCap, FDV/MCap, ATH Drawdown, Correlation)."
            );
            sb.AppendLine(
                "2. If an indicator is `N/A` or `insufficient_data`, explicitly state insufficient candle history—NEVER fabricate prices, events, or metrics."
            );
            sb.AppendLine("3. Apply the selected methodology: " + GetMethodologyInstructionEn(methodology));
            sb.AppendLine(
                "4. Include a structured **Forward Trajectory & Watchlist Scenarios** section (Bull / Base / Bear) with concrete invalidation levels and key metrics to monitor."
            );
            sb.AppendLine(
                "5. End with a brief compliance note: informational and quantitative research only, NOT financial or investment advice."
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"=== REAL-TIME COINBUCKET MARKET TELEMETRY (UTC: {now:yyyy-MM-dd HH:mm}, Interval: {interval}) ==="
            )
        );
        sb.AppendLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Global Snapshot: ActiveCoins={market.ActiveCoins}, TotalMarketCap=${market.TotalMarketCapUsd:N0}, TotalVolume24h=${market.TotalVolume24hUsd:N0}, BtcDominance={Fmt(market.BtcDominancePct, "%")}"
            )
        );

        if (vndPerUsd is { } vnd)
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Reference FX: 1 USD = {vnd:N0} VND"));
        }

        if (market.TopGainers.Count > 0)
        {
            sb.AppendLine(
                "Top 24h Gainers: "
                    + string.Join(
                        ", ",
                        market.TopGainers.Select(g =>
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{g.Symbol} (${FmtPrice(g.PriceUsd)}, {g.Change24hPct:+0.##;-0.##;0}%)"
                            )
                        )
                    )
            );
        }

        if (market.TopLosers.Count > 0)
        {
            sb.AppendLine(
                "Top 24h Losers: "
                    + string.Join(
                        ", ",
                        market.TopLosers.Select(l =>
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{l.Symbol} (${FmtPrice(l.PriceUsd)}, {l.Change24hPct:+0.##;-0.##;0}%)"
                            )
                        )
                    )
            );
        }

        foreach (var coin in coins)
        {
            sb.AppendLine();
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"--- ASSET: {coin.Name} ({coin.Symbol}, slug={coin.Slug}, rank=#{coin.Fundamental.Rank?.ToString(CultureInfo.InvariantCulture) ?? "N/A"}) ---"
                )
            );
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Snapshot: Price=${FmtPrice(coin.Price)}, Change24h={Fmt(coin.Change24hPct, "%")}, MarketCap={FmtMoney(coin.MarketCap)}, Volume24h={FmtMoney(coin.Volume24h)}, CompositeScore={coin.CompositeScore}/100 ({coin.TrendSignal}), Candles={coin.CandleCount}"
                )
            );
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Technical: RSI14={Fmt(coin.Technical.Rsi14)} [{coin.Technical.RsiSignal}], MACD={coin.Technical.MacdState} (Line={FmtPrice(coin.Technical.MacdLine)}, Signal={FmtPrice(coin.Technical.MacdSignal)}, Hist={FmtPrice(coin.Technical.MacdHistogram)}), SMA7=${FmtPrice(coin.Technical.Sma7)}, SMA25=${FmtPrice(coin.Technical.Sma25)}, EMA12=${FmtPrice(coin.Technical.Ema12)}, EMA26=${FmtPrice(coin.Technical.Ema26)}"
                )
            );
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Volatility & Levels: BB_Upper=${FmtPrice(coin.Technical.BollingerUpper)}, BB_Mid=${FmtPrice(coin.Technical.BollingerMiddle)}, BB_Lower=${FmtPrice(coin.Technical.BollingerLower)}, BB_Bandwidth={Fmt(coin.Technical.BollingerBandwidthPct, "%")}, BB_%B={Fmt(coin.Technical.BollingerPercentB)}, Support=${FmtPrice(coin.Technical.SupportLevel)}, Resistance=${FmtPrice(coin.Technical.ResistanceLevel)}"
                )
            );
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Quantitative Risk: PeriodReturn={Fmt(coin.Quantitative.PeriodReturnPct, "%")}, AnnualizedVol={Fmt(coin.Quantitative.AnnualizedVolatilityPct, "%")}, MaxDrawdown={Fmt(coin.Quantitative.MaxDrawdownPct, "%")}, SharpeLike={Fmt(coin.Quantitative.SharpeLikeRatio)}, Range24h={Fmt(coin.Quantitative.Range24hPct, "%")}"
                )
            );
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Fundamentals: LiquidityRatio={Fmt(coin.Fundamental.LiquidityRatioPct, "%")} ({coin.Fundamental.LiquidityTier}), Circulating={FmtSupply(coin.Fundamental.CirculatingSupply)}, Total={FmtSupply(coin.Fundamental.TotalSupply)}, Max={FmtSupply(coin.Fundamental.MaxSupply)}, CirculatingPct={Fmt(coin.Fundamental.CirculatingSupplyPct, "%")}, FDV={FmtMoney(coin.Fundamental.Fdv)}, FDV/MCap={Fmt(coin.Fundamental.FdvToMcapRatio, "x")}, ATH=${FmtPrice(coin.Fundamental.Ath)}, ATH_Drawdown={Fmt(coin.Fundamental.AthDrawdownPct, "%")}"
                )
            );
            sb.AppendLine(
                "Score Factors: " + string.Join("; ", coin.Factors.Select(f => $"{f.Label}={f.ValueText} [{f.Impact}]"))
            );
        }

        if (correlationMatrix.Count > 0)
        {
            var nonSelfPairs = correlationMatrix
                .Where(p => string.CompareOrdinal(p.SlugA, p.SlugB) < 0)
                .Select(p =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{p.SlugA}<->{p.SlugB}: {(p.Correlation is { } c ? c.ToString("0.####", CultureInfo.InvariantCulture) : "N/A")}"
                    )
                );
            sb.AppendLine();
            sb.AppendLine("Return Correlation Matrix (log returns): " + string.Join(", ", nonSelfPairs));
        }

        return sb.ToString();
    }

    private static string GetMethodologyInstructionVi(string methodology) =>
        methodology switch
        {
            "technical" =>
                "Phân tích Kỹ thuật chuyên sâu (Price Action, RSI-14, MACD, SMA7/25, EMA12/26, Bollinger Bands, Hỗ trợ/Kháng cự và vùng vô hiệu hóa).",
            "fundamental" =>
                "Phân tích Cơ bản & Tokenomics (Vốn hóa, Thứ hạng, Tỷ lệ thanh khoản Vol/MCap, FDV/MCap & áp lực pha loãng cung, tỷ lệ cung lưu hành, khoảng cách so với ATH).",
            "comparative" =>
                "Phân tích So sánh Định lượng đa tài sản (Sức mạnh tương đối, Hiệu suất/Rủi ro Sharpe-like, Biến động năm hóa, Max Drawdown, Ma trận tương quan và mức độ đa dạng hóa).",
            "outlook" =>
                "Xây dựng Triển vọng & Kịch bản Định lượng (Bull / Base / Bear) với ngưỡng kích hoạt, mức vô hiệu hóa và các chỉ số cần giám sát.",
            _ =>
                "Phân tích Tổng hợp Đa nhân tố (Kết hợp Kỹ thuật, Định lượng Rủi ro, Cơ bản/Tokenomics, Tương quan và Kịch bản theo dõi).",
        };

    private static string GetMethodologyInstructionEn(string methodology) =>
        methodology switch
        {
            "technical" =>
                "Technical Structure deep-dive (Price action, RSI-14, MACD, SMA7/25, EMA12/26, Bollinger Bands, Support/Resistance, and tactical invalidation levels).",
            "fundamental" =>
                "Fundamental & Tokenomics evaluation (Market Cap, Rank, Vol/MCap Liquidity Tier, FDV/MCap dilution overhang, circulating supply ratio, and ATH drawdown).",
            "comparative" =>
                "Multi-Asset Quantitative Comparison (Relative strength, risk-adjusted Sharpe-like ratio, annualized volatility, max drawdown, and correlation matrix diversification).",
            "outlook" =>
                "Scenario & Outlook Modeling (Bull / Base / Bear trajectories with concrete trigger thresholds, invalidation levels, and monitoring metrics).",
            _ =>
                "Comprehensive Multi-Factor Synthesis (Technical structure, Quantitative risk/return, Fundamental/Tokenomics, Cross-asset correlation, and Forward scenarios).",
        };

    private static string BuildDeterministicFallbackReport(
        string language,
        string methodology,
        string interval,
        IReadOnlyList<CoinAnalysisDto> coins,
        IReadOnlyList<CorrelationPairDto> correlationMatrix,
        MarketContextSnapshot market,
        decimal? vndPerUsd
    )
    {
        var sb = new StringBuilder();
        var isVi = language == "vi";

        sb.AppendLine(
            isVi
                ? $"### Báo cáo Nghiên cứu Định lượng CoinBucket ({methodology.ToUpperInvariant()} · Khung {interval})"
                : $"### CoinBucket Quantitative Research Report ({methodology.ToUpperInvariant()} · {interval} Interval)"
        );
        sb.AppendLine();
        sb.AppendLine(
            isVi
                ? $"> *Chế độ Dự phòng Định lượng: Được tổng hợp trực tiếp từ động cơ chỉ báo thời gian thực của CoinBucket (Vốn hóa thị trường theo dõi: **${market.TotalMarketCapUsd:N0}**, BTC Dominance: **{Fmt(market.BtcDominancePct, "%")}**{(vndPerUsd is { } vnd ? $", 1 USD ≈ {vnd:N0} VND" : "")}).*"
                : $"> *Quantitative Fallback Engine: Synthesized directly from CoinBucket's real-time indicator engine (Tracked Market Cap: **${market.TotalMarketCapUsd:N0}**, BTC Dominance: **{Fmt(market.BtcDominancePct, "%")}**{(vndPerUsd is { } vndEn ? $", 1 USD ≈ {vndEn:N0} VND" : "")}).*"
        );

        foreach (var coin in coins)
        {
            sb.AppendLine();
            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"#### {coin.Name} ({coin.Symbol}) — ${FmtPrice(coin.Price)} ({Fmt(coin.Change24hPct, "%")} 24h) | Score: {coin.CompositeScore}/100 ({coin.TrendSignal})"
                )
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Kỹ thuật ({coin.CandleCount} nến):** RSI(14) = `{Fmt(coin.Technical.Rsi14)}` (*{coin.Technical.RsiSignal}*), MACD = `{coin.Technical.MacdState}`, SMA7 = `${FmtPrice(coin.Technical.Sma7)}`, SMA25 = `${FmtPrice(coin.Technical.Sma25)}`, Bollinger %B = `{Fmt(coin.Technical.BollingerPercentB)}`. Hỗ trợ gần: `${FmtPrice(coin.Technical.SupportLevel)}` · Kháng cự gần: `${FmtPrice(coin.Technical.ResistanceLevel)}`."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Technical ({coin.CandleCount} candles):** RSI(14) = `{Fmt(coin.Technical.Rsi14)}` (*{coin.Technical.RsiSignal}*), MACD = `{coin.Technical.MacdState}`, SMA7 = `${FmtPrice(coin.Technical.Sma7)}`, SMA25 = `${FmtPrice(coin.Technical.Sma25)}`, Bollinger %B = `{Fmt(coin.Technical.BollingerPercentB)}`. Support: `${FmtPrice(coin.Technical.SupportLevel)}` · Resistance: `${FmtPrice(coin.Technical.ResistanceLevel)}`."
                    )
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Định lượng & Rủi ro:** Tỷ suất kỳ = `{Fmt(coin.Quantitative.PeriodReturnPct, "%")}`, Biến động năm hóa = `{Fmt(coin.Quantitative.AnnualizedVolatilityPct, "%")}`, Max Drawdown = `{Fmt(coin.Quantitative.MaxDrawdownPct, "%")}`, Sharpe-like = `{Fmt(coin.Quantitative.SharpeLikeRatio)}`."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Quantitative Risk:** Period Return = `{Fmt(coin.Quantitative.PeriodReturnPct, "%")}`, Annualized Volatility = `{Fmt(coin.Quantitative.AnnualizedVolatilityPct, "%")}`, Max Drawdown = `{Fmt(coin.Quantitative.MaxDrawdownPct, "%")}`, Sharpe-like = `{Fmt(coin.Quantitative.SharpeLikeRatio)}`."
                    )
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Cơ bản & Thanh khoản:** Rank `#{coin.Fundamental.Rank?.ToString(CultureInfo.InvariantCulture) ?? "N/A"}`, Vol/MCap = `{Fmt(coin.Fundamental.LiquidityRatioPct, "%")}` (*{coin.Fundamental.LiquidityTier}*), FDV/MCap = `{Fmt(coin.Fundamental.FdvToMcapRatio, "x")}`, Khoảng cách ATH = `{Fmt(coin.Fundamental.AthDrawdownPct, "%")}`."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Fundamentals & Liquidity:** Rank `#{coin.Fundamental.Rank?.ToString(CultureInfo.InvariantCulture) ?? "N/A"}`, Vol/MCap = `{Fmt(coin.Fundamental.LiquidityRatioPct, "%")}` (*{coin.Fundamental.LiquidityTier}*), FDV/MCap = `{Fmt(coin.Fundamental.FdvToMcapRatio, "x")}`, ATH Drawdown = `{Fmt(coin.Fundamental.AthDrawdownPct, "%")}`."
                    )
            );
        }

        if (correlationMatrix.Count > 0)
        {
            var nonSelf = correlationMatrix.Where(p => string.CompareOrdinal(p.SlugA, p.SlugB) < 0).ToList();
            if (nonSelf.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(isVi ? "#### Ma trận Tương quan (Log Returns)" : "#### Return Correlation Matrix");
                foreach (var pair in nonSelf)
                {
                    sb.AppendLine(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"- `{pair.SlugA}` ↔ `{pair.SlugB}`: **{Fmt(pair.Correlation)}**"
                        )
                    );
                }
            }
        }

        if (coins.Count > 0)
        {
            var primary = coins[0];
            sb.AppendLine();
            sb.AppendLine(
                isVi ? "#### Hướng phát triển & Kịch bản theo dõi" : "#### Forward Trajectory & Watchlist Scenarios"
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Kịch bản Tích cực (Bull):** {primary.Symbol} giữ vững hỗ trợ `${FmtPrice(primary.Technical.SupportLevel)}` và vượt dứt khoát kháng cự `${FmtPrice(primary.Technical.ResistanceLevel)}` kèm MACD duy trì trạng thái dương."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Bull Case:** {primary.Symbol} holds support at `${FmtPrice(primary.Technical.SupportLevel)}` and breaks above resistance at `${FmtPrice(primary.Technical.ResistanceLevel)}` with positive MACD momentum."
                    )
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Kịch bản Cơ sở (Base):** Giá tích lũy quanh SMA25 (`${FmtPrice(primary.Technical.Sma25)}`) với RSI(14) dao động vùng trung tính 40–60."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Base Case:** Consolidation around SMA25 (`${FmtPrice(primary.Technical.Sma25)}`) while RSI(14) oscillates in the 40–60 neutral band."
                    )
            );
            sb.AppendLine(
                isVi
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Kịch bản Thận trọng (Bear / Invalidation):** Đóng nến dưới hỗ trợ `${FmtPrice(primary.Technical.SupportLevel)}` làm gia tăng áp lực kiểm định lại vùng đáy biến động gần nhất."
                    )
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"- **Bear Case / Invalidation:** A sustained breakdown below support at `${FmtPrice(primary.Technical.SupportLevel)}` invalidates near-term bullish momentum."
                    )
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            isVi
                ? "*Lưu ý: Phân tích trên dựa trên dữ liệu thị trường thực tế để phục vụ nghiên cứu thông tin, không phải lời khuyên đầu tư tài chính.*"
                : "*Disclaimer: This quantitative analysis is for informational and research purposes only and does not constitute financial or investment advice.*"
        );

        return sb.ToString();
    }

    private static IReadOnlyList<string> BuildSuggestedPrompts(string language, IReadOnlyList<CoinAnalysisDto> coins)
    {
        var primary = coins.FirstOrDefault()?.Symbol ?? "BTC";
        var secondary = coins.Skip(1).FirstOrDefault()?.Symbol ?? "ETH";

        if (language == "vi")
        {
            return
            [
                $"Phân tích kỹ thuật chuyên sâu {primary} với các mốc hỗ trợ/kháng cự và kịch bản vô hiệu hóa",
                $"So sánh hiệu suất điều chỉnh rủi ro (Sharpe, Volatility, Max Drawdown) giữa {primary} và {secondary}",
                $"Đánh giá thanh khoản Vol/MCap và rủi ro pha loãng FDV của {primary}",
                $"Xây dựng 3 kịch bản Bull / Base / Bear cho {primary} trong 7 ngày tới",
            ];
        }

        return
        [
            $"Deep-dive technical structure for {primary} with support/resistance and invalidation levels",
            $"Compare risk-adjusted return (Sharpe, Volatility, Max Drawdown) between {primary} and {secondary}",
            $"Evaluate {primary} liquidity (Vol/MCap) and FDV dilution overhang",
            $"Model Bull / Base / Bear scenarios for {primary} over the next 7 days",
        ];
    }

    private static string ResolveEffectiveLanguage(string requestedLanguage, IReadOnlyList<AiChatMessageDto> messages)
    {
        var lastUser = messages
            .LastOrDefault(m => string.Equals(m.Role?.Trim(), "user", StringComparison.OrdinalIgnoreCase))
            ?.Content;

        if (!string.IsNullOrWhiteSpace(lastUser) && ContainsVietnameseSignals(lastUser))
        {
            return "vi";
        }

        return requestedLanguage.Trim().ToLowerInvariant();
    }

    private static bool ContainsVietnameseSignals(string text)
    {
        foreach (var ch in text)
        {
            if (
                (ch >= '\u00C0' && ch <= '\u1EF9')
                && "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ".Contains(
                    ch
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static string Fmt(decimal? value, string suffix = "") =>
        value is { } v ? string.Create(CultureInfo.InvariantCulture, $"{v:0.##}{suffix}") : "N/A";

    private static string FmtPrice(decimal? value)
    {
        if (value is not { } v)
        {
            return "N/A";
        }

        var abs = Math.Abs(v);
        if (abs >= 100m)
        {
            return v.ToString("N2", CultureInfo.InvariantCulture);
        }

        if (abs >= 1m)
        {
            return v.ToString("0.####", CultureInfo.InvariantCulture);
        }

        return v.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private static string FmtMoney(decimal? value) =>
        value is { } v ? string.Create(CultureInfo.InvariantCulture, $"${v:N0}") : "N/A";

    private static string FmtSupply(decimal? value) =>
        value is { } v ? string.Create(CultureInfo.InvariantCulture, $"{v:N0}") : "N/A";

    private sealed record CoinDirectoryEntry(Guid Id, string Slug, string Symbol, string Name, int? Rank);

    private sealed record MoverSummary(string Symbol, decimal PriceUsd, decimal Change24hPct);

    private sealed record MarketContextSnapshot(
        decimal TotalMarketCapUsd,
        decimal TotalVolume24hUsd,
        decimal? BtcDominancePct,
        int ActiveCoins,
        IReadOnlyList<MoverSummary> TopGainers,
        IReadOnlyList<MoverSummary> TopLosers
    );
}
