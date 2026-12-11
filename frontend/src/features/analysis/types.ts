/**
 * Quantitative, technical & AI analysis API types — PINNED contract until
 * `npm run gen:api` regenerates `src/lib/api/schema.d.ts` with these routes.
 */

export type AnalysisInterval = '15m' | '1h' | '4h' | '1d'

export type TrendSignal =
  | 'strong_bullish'
  | 'bullish'
  | 'neutral'
  | 'bearish'
  | 'strong_bearish'

export type FactorImpact = 'positive' | 'negative' | 'neutral'

export type AnalysisMethodology =
  | 'comprehensive'
  | 'technical'
  | 'fundamental'
  | 'comparative'
  | 'outlook'

export type TechnicalIndicatorsDto = {
  rsi14: number | null
  rsiSignal: string | null
  sma7: number | null
  sma25: number | null
  ema12: number | null
  ema26: number | null
  macdLine: number | null
  macdSignal: number | null
  macdHistogram: number | null
  macdState: string | null
  bollingerUpper: number | null
  bollingerMiddle: number | null
  bollingerLower: number | null
  bollingerBandwidthPct: number | null
  bollingerPercentB: number | null
  supportLevel: number | null
  resistanceLevel: number | null
}

export type QuantitativeMetricsDto = {
  periodReturnPct: number | null
  annualizedVolatilityPct: number | null
  maxDrawdownPct: number | null
  sharpeLikeRatio: number | null
  range24hPct: number | null
}

export type FundamentalMetricsDto = {
  rank: number | null
  liquidityRatioPct: number | null
  liquidityTier: string | null
  circulatingSupply: number | null
  totalSupply: number | null
  maxSupply: number | null
  circulatingSupplyPct: number | null
  fdv: number | null
  fdvToMcapRatio: number | null
  ath: number | null
  athDrawdownPct: number | null
}

export type AnalysisFactorDto = {
  key: string
  label: string
  impact: FactorImpact
  valueText: string
}

export type IndicatorSeriesPointDto = {
  time: number | string
  rsi14: number | null
  macdLine: number | null
  macdSignal: number | null
  macdHistogram: number | null
}

/** GET /api/market/coins/{slug}/analysis response. */
export type CoinAnalysisDto = {
  slug: string
  symbol: string
  name: string
  interval: string
  candleCount: number
  currency: string
  price: number
  change24hPct: number | null
  marketCap: number | null
  volume24h: number | null
  technical: TechnicalIndicatorsDto
  quantitative: QuantitativeMetricsDto
  fundamental: FundamentalMetricsDto
  compositeScore: number
  trendSignal: TrendSignal
  factors: AnalysisFactorDto[]
  series?: IndicatorSeriesPointDto[]
  computedAt: string
}

export type ComparisonPointDto = {
  time: number | string
  price: number
  pctReturn: number
  base100: number
}

export type ComparisonSeriesDto = {
  slug: string
  symbol: string
  name: string
  points: ComparisonPointDto[]
}

export type CorrelationEntryDto = {
  slugA: string
  slugB: string
  correlation: number
}

/** GET /api/market/analysis/compare response. */
export type CoinComparisonDto = {
  interval: string
  currency: string
  coins: CoinAnalysisDto[]
  series: ComparisonSeriesDto[]
  correlationMatrix: CorrelationEntryDto[]
  computedAt: string
}

/** GET /api/market/analysis/models entry. */
export type AiModelOptionDto = {
  id: string
  label: string
  provider: string
  isDefault: boolean
  isFree: boolean
}

export type AiChatMessage = {
  role: 'user' | 'assistant'
  content: string
}

/** POST /api/market/analysis/chat request body. */
export type AiAnalysisChatRequest = {
  messages: AiChatMessage[]
  focusSlugs?: string[]
  methodology?: AnalysisMethodology
  language?: 'vi' | 'en'
  interval?: AnalysisInterval
  model?: string
}

/** POST /api/market/analysis/chat response. */
export type AiAnalysisChatResponseDto = {
  reply: string
  modelUsed: string
  usedFallback: boolean
  methodology: AnalysisMethodology | string
  analyzedCoins: CoinAnalysisDto[]
  correlationMatrix: CorrelationEntryDto[]
  suggestedPrompts: string[]
  generatedAt: string
}

export type SentimentBreakdownDto = {
  breadthScore: number
  momentumScore: number
  stabilityScore: number
  liquidityScore: number
  btcRsi14: number | null
  btcVolatilityPct: number | null
}

export type MarketBreadthDto = {
  totalCoins: number
  advancers: number
  decliners: number
  unchanged: number
  advancersPct: number
  weightedChange24hPct: number | null
}

export type LiquidityLeaderDto = {
  slug: string
  symbol: string
  name: string
  imageUrl: string | null
  price: number
  change24hPct: number | null
  marketCap: number
  volume24h: number
  liquidityRatioPct: number
}

export type SectorPerformanceDto = {
  id: string
  name: string
  coinCount: number
  marketCap: number
  volume24h: number
  weightedChange24hPct: number | null
}

/** GET /api/market/intelligence response. */
export type MarketIntelligenceDto = {
  sentimentIndex: number
  sentimentRegime: string
  breakdown: SentimentBreakdownDto
  breadth: MarketBreadthDto
  liquidityLeaders: LiquidityLeaderDto[]
  sectors: SectorPerformanceDto[]
  computedAt: string
  currency: string
}

export type ScreenerRsiZone = 'oversold' | 'neutral' | 'overbought'
export type ScreenerMacdState = 'bullish' | 'bearish'
export type ScreenerLiquidityTier = 'high' | 'moderate'

export type ScreenerParams = {
  rsiZone?: ScreenerRsiZone
  macdState?: ScreenerMacdState
  trend?: TrendSignal
  liquidityTier?: ScreenerLiquidityTier
  category?: string
  interval?: AnalysisInterval
  currency?: string
  limit?: number
}

export type ScreenerCoinDto = {
  slug: string
  symbol: string
  name: string
  imageUrl: string | null
  rank: number | null
  price: number
  change24hPct: number | null
  marketCap: number | null
  volume24h: number | null
  rsi14: number | null
  rsiSignal: string | null
  macdState: string | null
  annualizedVolatilityPct: number | null
  liquidityRatioPct: number | null
  liquidityTier: string | null
  athDrawdownPct: number | null
  compositeScore: number
  trendSignal: TrendSignal
  categories?: string[]
}

/** GET /api/market/screener response. */
export type ScreenerResponseDto = {
  totalScanned: number
  matchedCount: number
  items: ScreenerCoinDto[]
  computedAt: string
  currency: string
}

/** Pinned OpenAPI path additions for the Market analysis & AI endpoints. */
export type AnalysisPinnedPaths = {
  '/api/market/coins/{slug}/analysis': {
    get: {
      parameters: {
        path: { slug: string }
        query: { interval?: AnalysisInterval; limit?: number; currency?: string }
      }
      responses: {
        200: { content: { 'application/json': CoinAnalysisDto } }
      }
    }
  }
  '/api/market/analysis/compare': {
    get: {
      parameters: {
        query: { slugs: string; interval?: AnalysisInterval; limit?: number; currency?: string }
      }
      responses: {
        200: { content: { 'application/json': CoinComparisonDto } }
      }
    }
  }
  '/api/market/analysis/models': {
    get: {
      responses: {
        200: { content: { 'application/json': AiModelOptionDto[] } }
      }
    }
  }
  '/api/market/analysis/chat': {
    post: {
      requestBody: { content: { 'application/json': AiAnalysisChatRequest } }
      responses: {
        200: { content: { 'application/json': AiAnalysisChatResponseDto } }
      }
    }
  }
  '/api/market/intelligence': {
    get: {
      parameters: {
        query: { currency?: string }
      }
      responses: {
        200: { content: { 'application/json': MarketIntelligenceDto } }
      }
    }
  }
  '/api/market/screener': {
    get: {
      parameters: {
        query: {
          rsiZone?: ScreenerRsiZone
          macdState?: ScreenerMacdState
          trendSignal?: TrendSignal
          liquidityTier?: ScreenerLiquidityTier
          category?: string
          currency?: string
          limit?: number
        }
      }
      responses: {
        200: { content: { 'application/json': ScreenerResponseDto } }
      }
    }
  }
}
