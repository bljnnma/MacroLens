using Scorecard.Api.Domain;
using Scorecard.Api.Scoring.Contributors;

namespace Scorecard.Api.Infrastructure.Database.Seed;

public sealed record SeedBundle(
    List<Factor> Factors,
    List<Indicator> Indicators,
    List<Asset> Assets,
    List<MarketSeries> Series,
    List<ScoringProfile> Profiles,
    List<IndicatorRelease> Releases,
    List<SeriesObservation> Observations);

/// <summary>
/// Reasons a currency's CPI is still on fixture data, so the gap is recorded in
/// code rather than only in a commit message.
/// </summary>
public static class C3bGaps
{
    public const string JpyCpi =
        "OECD's Japanese CPI series ends 2021-06; e-Stat requires a registered API key.";
}

/// <summary>
/// Reference data plus one coherent macro fixture: a soft landing. The Fed is
/// cutting into resilient labour, US inflation is undershooting, the dollar and
/// real yields sit near one-year lows, and the ECB is still tightening.
///
/// Values are chosen to reproduce `c` under the bands in scoring-spec.md §4 —
/// e.g. US CPI 2.7 vs 2.8 gives d = -0.10, which meets band_minor but not
/// band_major, hence -1. The whole set is exercised by the golden-file tests.
/// </summary>
public static partial class SeedData
{
    public static readonly string[] Currencies = ["USD", "EUR", "GBP", "JPY", "AUD", "CHF", "CAD", "NZD"];

    /// <summary>
    /// The CFTC's report is AS OF Tuesday and published the following Friday at
    /// 15:30 ET — three days, not the six a generic weekly period end assumes.
    ///
    /// Those three days were a real defect, not a rounding detail. The scoring
    /// loader ignores a release whose ReleasedAt is still ahead of now, so a
    /// Friday print stayed invisible to the engine until Monday while the COT
    /// board, which reads the newest row outright, showed it immediately. For
    /// three days every week the board and the score disagreed — on 2026-08-23
    /// the board had NASDAQ at -12.1K and the engine scored -42.9K from the week
    /// before.
    /// </summary>
    public const int CftcPublicationLagDays = 3;

    private static Guid Id(string key) => new(System.Security.Cryptography.MD5.HashData(
        System.Text.Encoding.UTF8.GetBytes(key)));

    private static LocalizedText L(string mn, string en) => new(mn, en);

    public static SeedBundle Build(DateTimeOffset asOf)
    {
        var factors = Factors();
        var indicators = Indicators();
        var assets = Assets();
        var series = Series();
        var profiles = Profiles(asOf);
        var releases = Releases(indicators, asOf);
        var observations = Observations(series, asOf);

        return new SeedBundle(factors, indicators, assets, series, profiles, releases, observations);
    }

    /// <summary>
    /// Published central bank mandates. Tolerance is half the official band where
    /// one exists, otherwise 0.5pp.
    ///
    /// Sourced from each bank's own mandate, not from a data provider — these are
    /// legal or statutory objectives that change once a decade, and treating them
    /// as a feed would add an integration for a constant.
    /// </summary>
    public static List<CurrencyPolicy> CurrencyPolicies() =>
    [
        // Point targets, no published band.
        P("USD", 2.0m, 0.5m, "Холбооны нөөцийн систем", "Federal Reserve"),
        P("EUR", 2.0m, 0.5m, "Европын Төв Банк", "European Central Bank"),
        P("JPY", 2.0m, 0.5m, "Японы Банк", "Bank of Japan"),

        // Point target with an official ±1pp threshold: outside it the Governor
        // must write to the Chancellor, which is as explicit as a band gets.
        P("GBP", 2.0m, 1.0m, "Английн Банк", "Bank of England"),

        // Published bands — target is the midpoint, tolerance is half the width.
        P("AUD", 2.5m, 0.5m, "Австралийн Нөөцийн Банк", "Reserve Bank of Australia"),
        P("NZD", 2.0m, 1.0m, "Шинэ Зеландын Нөөцийн Банк", "Reserve Bank of New Zealand"),
        P("CAD", 2.0m, 1.0m, "Канадын Банк", "Bank of Canada"),

        // "Below 2%" — a 0-2% range, so the midpoint is 1.0.
        P("CHF", 1.0m, 1.0m, "Швейцарийн Үндэсний Банк", "Swiss National Bank")
    ];

    private static CurrencyPolicy P(string code, decimal target, decimal tolerance, string mn, string en) =>
        new()
        {
            CurrencyCode = code,
            InflationTarget = target,
            ToleranceBand = tolerance,
            Authority = L(mn, en)
        };

    public static List<Factor> Factors() =>
    [
        F(FactorCodes.Rate, 1, FactorCategory.Policy, FactorScope.CurrencyScoped,
            L("Бодлогын хүү", "Policy rate"), L("Хүү", "Rate"),
            L("Төв банкны бодлогын хүү болон түүний өөрчлөлтийн чиглэл.", "Central bank policy rate level and direction.")),
        F(FactorCodes.Cpi, 2, FactorCategory.Inflation, FactorScope.CurrencyScoped,
            L("Инфляци", "Inflation"), L("CPI", "CPI"),
            L("Хэрэглээний үнийн индекс.", "Consumer price index.")),
        F(FactorCodes.Gdp, 3, FactorCategory.Growth, FactorScope.CurrencyScoped,
            L("ДНБ-ий өсөлт", "GDP growth"), L("GDP", "GDP"),
            L("ДНБ өмнөх улирлаас хэрхэн өөрчлөгдсөнийг харуулна.", "Quarter-on-quarter output growth.")),
        F(FactorCodes.Pmi, 4, FactorCategory.Growth, FactorScope.CurrencyScoped,
            L("PMI", "PMI"), L("PMI", "PMI"),
            L("PMI 50-аас дээш бол бизнесийн идэвх нэмэгдэж, доош бол буурч байгааг илтгэнэ.", "Above 50 signals expansion.")),
        // LABOUR, not NFP: the factor is scored from the harmonised unemployment
        // rate for every currency, and a heatmap column reading "NFP" above a
        // 6.3% figure would look like a payrolls number.
        F(FactorCodes.Labour, 5, FactorCategory.Labour, FactorScope.CurrencyScoped,
            L("Хөдөлмөрийн зах зээл", "Labour market"), L("LABOUR", "LABOUR"),
            L("Ажилгүйдлийн түвшин өсөх нь валютын үнэлгээнд сөргөөр нөлөөлнө.",
              "Unemployment rate. A rising rate weakens the currency.")),

        // Retired in profile v2 but still present: historical factor rows are
        // stamped NFP and the catalogue must keep explaining what they were.
        F(FactorCodes.Nfp, 50, FactorCategory.Labour, FactorScope.CurrencyScoped,
            L("Non-Farm Payrolls (ашиглахаа больсон)", "Non-Farm Payrolls (retired)"),
            L("NFP", "NFP"),
            L("Үнэлгээний профайл v2-оос LABOUR хүчин зүйлээр сольсон. Одоогийн онооны тооцоонд ашиглахгүй.",
              "Replaced by LABOUR in profile v2. Not scored: its signal lives in the surprise against consensus, which no free provider publishes.")),
        // UsdScoped, like DXY and YIELD, and that is the whole design: initial
        // claims exist only for the United States, so there is no differential to
        // form. Reading it as a currency-scoped factor would score EURUSD off one
        // leg and call the result a comparison. Scoped to the dollar, it says
        // what it actually is — a reading on the US labour market, applied
        // through each asset's own dollar exposure.
        F(FactorCodes.Claims, 12, FactorCategory.Labour, FactorScope.UsdScoped,
            L("Jobless claims", "Jobless claims"), L("CLAIMS", "CLAIMS"),
            L("АНУ-д анх удаа ажилгүйдлийн тэтгэмж хүссэн өргөдлийн тоог 4 долоо хоногийн дунджаар харуулна. Хөрөнгө бүрийн USD-тай хамаарлыг ашиглан оноо тооцно. Өргөдлийн тоо буурах нь USD-ийн үнэлгээнд эерэг нөлөөтэй.",
              "US weekly initial claims, four-week average. United States only — not a currency differential; it applies through each asset's dollar exposure. Falling claims support the dollar.")),
        F(FactorCodes.Retail, 6, FactorCategory.Growth, FactorScope.CurrencyScoped,
            L("Жижиглэн худалдаа", "Retail sales"), L("Retail", "Retail"),
            L("Хэрэглэгчийн эрэлтийн шууд хэмжүүр.", "The most direct read on consumer demand.")),
        F(FactorCodes.Dxy, 7, FactorCategory.Sentiment, FactorScope.UsdScoped,
            L("Долларын хүч", "Dollar strength"), L("DXY", "DXY"),
            L("Fed-ийн өргөн долларын индексийг сүүлийн нэг жилийн түүхтэй нь percentile-аар харьцуулна. Энэ индексийн сагс, суурь нь ICE DXY-ээс өөр тул тоон утгууд нь ялгаатай.",
              "Where the dollar sits in its one-year distribution, measured on the Fed's broad index — the number will not match the ICE DXY on a trading platform.")),
        F(FactorCodes.Yield, 8, FactorCategory.Policy, FactorScope.UsdScoped,
            L("Бодит өгөөж", "Real yield"), L("Yield", "Yield"),
            L("АНУ-ын 10 жилийн бодит өгөөж.", "US 10-year real yield.")),
        F(FactorCodes.Cot, 9, FactorCategory.Positioning, FactorScope.CurrencyScoped,
            L("COT Positioning", "Positioning (COT)"), L("COT", "COT"),
            L("CFTC тайлан дахь non-commercial оролцогчдын Net position буюу Long ба Short гэрээний зөрүү.",
              "Net speculative positioning from the CFTC report. Not an economic release.")),
        // UsdScoped is a white lie with a purpose: the scope's only two consumers
        // are the differential (which this factor never enters — the contributor
        // reads the asset symbol directly) and the market snapshot's currency
        // averages (which an asset-level price trend must stay out of, exactly
        // as UsdScoped factors do). A third scope value would model the truth
        // more precisely and change no behaviour.
        // Never weighted by any profile — see FactorCodes.Season. It exists so
        // the monthly closes behind /seasonality ride the same ingestion,
        // scheduling and provenance machinery as everything else.
        F(FactorCodes.Season, 11, FactorCategory.Technical, FactorScope.UsdScoped,
            L("Улирлын хандлага", "Seasonality"), L("SEASON", "SEASON"),
            L("Сарын хаалтын үнээр улирлын хандлагыг харьцуулна. Өмнөх жилүүдийн хандлага давтагдах баталгаа байхгүй тул макро оноонд оруулдаггүй.",
              "Long history of month-end closes. NOT scored: that past Mays were weak is a fact, while a claim that the next May will be weak is a forecast — which this platform does not make.")),
        F(FactorCodes.Trend, 10, FactorCategory.Technical, FactorScope.UsdScoped,
            L("Үнийн тренд", "Price trend"), L("TREND", "TREND"),
            L("3 ба 14 өдрийн SMA-ийн байрлал, 14 өдрийн SMA-ийн чиглэлээр үнийн трендийг үнэлнэ.",
              "Where the 3-day average sits against the 14-day. Not a forecast — a statement of which side of its two-week average price has been."))
    ];

    private static Factor F(string code, int order, FactorCategory cat, FactorScope scope,
        LocalizedText name, LocalizedText shortName, LocalizedText desc) =>
        new()
        {
            Id = Id($"factor:{code}"),
            Code = code,
            DisplayOrder = order,
            Category = cat,
            Scope = scope,
            Name = name,
            ShortName = shortName,
            Description = desc
        };

    public static List<Indicator> Indicators()
    {
        var indicators = BaseIndicators();

        foreach (var indicator in indicators)
        {
            if (!UsdProviderMap.TryGetValue(indicator.Code, out var mapping)) continue;
            indicator.ProviderSeriesId = mapping.Series;
            indicator.Transform = mapping.Transform;
            indicator.IsProxy = mapping.IsProxy;
            indicator.MaxAgeDays = mapping.MaxAgeDays;
        }

        return indicators;
    }

    private static List<Indicator> BaseIndicators() =>
    [
        I("POLICY_RATE", FactorCodes.Rate, FactorCategory.Policy, 1, IndicatorUnit.Percent, 0.10m, 0.25m, 400, Impact.High,
            L("Бодлогын хүү", "Policy rate"),
            L("Төв банкны суурь хүү.", "The central bank's benchmark rate.")),
        // 130 days, not 60: after C3b this indicator serves seven currencies and
        // New Zealand publishes CPI quarterly. A monthly-sized window would make
        // NZD's CPI permanently unavailable. The cost is that a genuinely late
        // monthly print is tolerated longer than it should be — MaxAgeDays lives
        // on the indicator, so it cannot yet differ per currency.
        I("CPI_YOY", FactorCodes.Cpi, FactorCategory.Inflation, 1, IndicatorUnit.PercentagePoints, 0.10m, 0.30m, 130, Impact.High,
            L("Хэрэглээний үнийн индекс (YoY)", "Consumer Price Index (YoY)"),
            L("Хэрэглээний сагсны үнэ өмнөх оны мөн үеэс хэрхэн өөрчлөгдсөнийг харуулна.", "Year-on-year change in a basket of goods.")),
        I("GDP_QOQ", FactorCodes.Gdp, FactorCategory.Growth, 1, IndicatorUnit.PercentagePoints, 0.20m, 0.60m, 130, Impact.High,
            L("ДНБ-ий улирлын өсөлт", "GDP (QoQ)"),
            L("Өмнөх улиралтай харьцуулсан өөрчлөлт.", "Change against the previous quarter.")),
        I("PMI_MFG", FactorCodes.Pmi, FactorCategory.Growth, 1, IndicatorUnit.Index, 0.50m, 1.50m, 60, Impact.High,
            L("Үйлдвэрлэлийн идэвх (PMI proxy)", "Manufacturing Activity Proxy (PMI Proxy)"),
            L("ISM PMI-ийн оронд Нью-Йорк, Далласын Fed-ийн үйлдвэрлэлийн судалгааны дунджийг ашигладаг. Энэ нь үйлдвэрлэлийн идэвхийг төлөөлөх proxy үзүүлэлт бөгөөд ISM PMI-тэй ижил хэмжүүр биш.",
              "ISM's PMI is licensed and not redistributable, so this blends the New York and Dallas Fed regional manufacturing surveys instead. It is a proxy for the same signal, not the PMI itself.")),
        I("NFP", FactorCodes.Nfp, FactorCategory.Labour, 1, IndicatorUnit.Thousands, 25m, 75m, 60, Impact.High,
            L("Хөдөө аж ахуйн бус ажлын байр", "Non-Farm Payrolls"),
            L("АНУ-ын сарын ажлын байрны өөрчлөлт.", "Monthly US payroll change.")),
        I("EMPLOY_CHANGE", FactorCodes.Labour, FactorCategory.Labour, 1, IndicatorUnit.Thousands, 10m, 30m, 60, Impact.Medium,
            L("Хөдөлмөр эрхлэлтийн өөрчлөлт", "Employment Change"),
            L("АНУ-аас бусад эдийн засгийн ажил эрхлэлтийн өөрчлөлт.", "Employment change outside the US.")),
        // Higher unemployment weakens a currency, so this one inverts.
        //
        // 150 days, not 60: after the labour integration this indicator serves
        // seven currencies and their publication lags differ sharply — the euro
        // area lands two months after the period, the UK four, and Switzerland's
        // harmonised rate three to four. A 60-day window would make the slower
        // reporters permanently unavailable. The scheduler's overdue flag
        // (45 days without a change, see architecture.md §6.5) is the watchdog
        // for a genuinely dead feed; MaxAgeDays only decides usability.
        I("UNEMPLOYMENT", FactorCodes.Labour, FactorCategory.Labour, -1, IndicatorUnit.PercentagePoints, 0.10m, 0.30m, 150, Impact.Medium,
            L("Ажилгүйдлийн түвшин", "Unemployment Rate"),
            L("Ажиллах хүчинд ажилгүй иргэдийн эзлэх хувь.", "Share of the labour force out of work.")),
        // Falling claims mean a tightening labour market, so this inverts — the
        // same CurrencyDirection mechanism UNEMPLOYMENT uses, kept on the
        // indicator rather than the profile so every market inherits it.
        //
        // MaxAgeDays 21, not 7: the report is weekly with a five-day lag, and US
        // federal holidays push it further. 21 tolerates one missed week without
        // letting a genuinely dead feed score. The lesson is DXY's — a weekly
        // series given a weekly-sized window voids itself every weekend.
        I("JOBLESS_CLAIMS", FactorCodes.Claims, FactorCategory.Labour, -1, IndicatorUnit.ThousandsCount, 8m, 25m, 21, Impact.High,
            L("Initial jobless claims (4 долоо хоногийн дундаж)",
              "Initial Jobless Claims (4-week average)"),
            L("АНУ-д анх удаа ажилгүйдлийн тэтгэмж хүссэн өргөдлийн тооны 4 долоо хоногийн дундаж. Долоо хоног бүр шинэчлэгдэнэ. Өргөдлийн тоо буурах нь хөдөлмөрийн зах зээл сайжирч, өсөх нь суларч байгааг илтгэнэ.",
              "How many people filed for unemployment benefits for the first time in the US, as a four-week moving average. The fastest macro reading there is — it does not wait for a month to close. Falling means a tightening labour market, rising means a loosening one.")),
        I("RETAIL_MOM", FactorCodes.Retail, FactorCategory.Growth, 1, IndicatorUnit.PercentagePoints, 0.20m, 0.50m, 60, Impact.Medium,
            L("Жижиглэн худалдаа (MoM)", "Retail Sales (MoM)"),
            L("Борлуулалтын сарын өөрчлөлт.", "Month-on-month change in retail sales.")),
        // MaxAgeDays 30, not tighter: the report is weekly with a 3-day
        // publication lag, and US federal holidays slip it further. 30 tolerates
        // one missed report; the scheduler's overdue flag catches a dead feed.
        I("COT_NET", FactorCodes.Cot, FactorCategory.Positioning, 1, IndicatorUnit.Thousands, 2.0m, 15.0m, 30, Impact.Medium,
            L("COT Net position", "COT Net Positioning"),
            L("CFTC-ийн долоо хоног тутмын тайлан дахь non-commercial оролцогчдын Long гэрээнээс Short гэрээг хассан дүн, мянган гэрээгээр. USD-ийн хувьд ICE Dollar Index гэрээг ашиглана.",
              "The CFTC's weekly report: net non-commercial (speculative) longs minus shorts, in thousands of contracts. USD reads through the ICE dollar index contract.")),
        // MaxAgeDays 6: ECB publishes every TARGET2 business day, so Friday's
        // rate must survive the weekend plus a Monday holiday. FRED's NASDAQ100
        // rides the same window.
        // MaxAgeDays 45: month-end closes, so the newest is up to a month old by
        // construction and a late provider adds more. Nothing scores from it —
        // the window only governs whether /seasonality calls its data current.
        I("MONTHLY_CLOSE", FactorCodes.Season, FactorCategory.Technical, 1, IndicatorUnit.Absolute, 0m, 0m, 45, Impact.Low,
            L("Сарын хаалтын үнэ", "Month-end close"),
            L("Улирлын хандлагыг тооцох сарын үнийн өгөгдөл. Валютын хосуудад ECB-ийн ханш, бусад хөрөнгөд тохируулсан эх сурвалжийн сарын үнийг ашиглана.",
              "The raw material of the seasonality view. Pair quotes from the ECB's monthly reference rates, gold from Alpha Vantage's monthly series, indices from FRED.")),
        I("TREND", FactorCodes.Trend, FactorCategory.Technical, 1, IndicatorUnit.Absolute, 0m, 0m, 6, Impact.Medium,
            L("Өдрийн хаалтын үнэ", "Daily close"),
            L("Үнийн трендийг тооцох өдрийн өгөгдөл. Валютын хосуудын ханшийг ECB-ийн лавлах ханшаас гаргаж, бусад хөрөнгийн үнийг тохируулсан эх сурвалжаас авна.",
              "Pair quotes from the ECB's daily reference rates (crosses by ratio), Nasdaq from FRED. The raw material of the trend factor.")),
        I("DXY_INDEX", FactorCodes.Dxy, FactorCategory.Sentiment, 1, IndicatorUnit.Index, 0m, 0m, 5, Impact.Medium,
            L("АНУ долларын өргөн индекс (Fed)", "US Dollar Index (Fed broad)"),
            L("Fed-ийн худалдааны жингээр тооцсон өргөн долларын индекс. Суурь: 2006 он = 100. ICE DXY-ээс өөр сагс, суурьтай.",
              "The Federal Reserve's broad trade-weighted index, 2006 = 100. Not the ICE DXY.")),
        I("US10Y_REAL", FactorCodes.Yield, FactorCategory.Policy, 1, IndicatorUnit.Percent, 0m, 0m, 5, Impact.High,
            L("АНУ-ын 10 жилийн бодит өгөөж", "US 10Y Real Yield"),
            L("Нэрлэсэн өгөөжөөс breakeven инфляцийг хассан утга.", "Nominal yield minus breakeven inflation."))
    ];

    private static Indicator I(string code, string factorCode, FactorCategory cat, short direction,
        IndicatorUnit unit, decimal minor, decimal major, int maxAge, Impact impact,
        LocalizedText name, LocalizedText desc) =>
        new()
        {
            Id = Id($"indicator:{code}"),
            Code = code,
            FactorCode = factorCode,
            Category = cat,
            CurrencyDirection = direction,
            Unit = unit,
            BandMinor = minor,
            BandMajor = major,
            MaxAgeDays = maxAge,
            Impact = impact,
            Name = name,
            Description = desc,
            WhyItMatters = desc,
            HowItAffects = desc
        };

    /// <summary>
    /// FRED backing for the USD indicators — the C3a scope. Everything here is
    /// free and carries no redistribution restriction, unlike the licensed
    /// consensus and PMI products.
    ///
    /// Keyed by indicator code; the currency is always USD because FRED's
    /// international coverage is stale or discontinued (see docs).
    /// </summary>
    public static readonly Dictionary<string, (string Series, SeriesTransform Transform, bool IsProxy, int MaxAgeDays)> UsdProviderMap =
        new(StringComparer.Ordinal)
        {
            // Fed funds target upper bound. Published daily but resampled to
            // month-end: scored daily, a rate that moves twice a year would show
            // no direction on 99% of days.
            ["POLICY_RATE"] = ("DFEDTARU", SeriesTransform.LevelMonthly, false, 400),

            // Index -> year-over-year percent, which is the figure traders quote.
            ["CPI_YOY"] = ("CPIAUCSL", SeriesTransform.YearOverYearPercent, false, 75),

            // NFP/PAYEMS is deliberately absent. Payrolls carry their signal in
            // the surprise against consensus, which no free provider publishes,
            // and scoring USD on payrolls while every other currency is scored on
            // the unemployment rate would compare two different statistics across
            // a pair. USD now uses the same harmonised rate as the rest; NFP
            // remains in the catalogue and on the calendar.

            ["RETAIL_MOM"] = ("RSAFS", SeriesTransform.PeriodOverPeriodPercent, false, 75),

            // Quarterly: 130 days covers the lag between quarter end and release.
            ["GDP_QOQ"] = ("GDPC1", SeriesTransform.PeriodOverPeriodPercent, false, 200),

            // ISM is licensed and absent from FRED. Empire State and Dallas Fed
            // are free, current, and directionally the same signal — blended and
            // labelled a proxy rather than passed off as PMI.
            ["PMI_MFG"] = ("GACDISA066MSFRBNY,BACTSAMFRBDAL", SeriesTransform.BlendAverage, true, 75)
        };

    /// <summary>One (indicator, currency) → provider mapping, before it becomes a row.</summary>
    public sealed record IndicatorSourceSeed(
        string IndicatorCode,
        string Currency,
        DataSource Provider,
        string ProviderSeriesId,
        SeriesTransform Transform,
        SyncCadence Cadence,
        /// <summary>
        /// Days from period start to publication. Null uses the cadence's
        /// period end — right for a monthly print, wrong for both of the weekly
        /// feeds here, which publish on schedules of their own.
        /// </summary>
        int? PublicationLagDays = null);

    /// <summary>
    /// Every non-USD (indicator, currency) → provider mapping — the C3b scope.
    ///
    /// Three providers rather than seven national statistics agencies. Each was
    /// checked against the live API before being written here, which is what
    /// kept three dead integrations out of the codebase:
    /// <list type="bullet">
    /// <item>ECB <c>ICP</c> — discontinued February 2026</item>
    /// <item>Eurostat <c>prc_hicp_manr</c> — archived, ends 2025-12</item>
    /// <item>OECD <c>DF_QNA</c> (GDP) — ends 2024-Q1 for every area needed</item>
    /// </list>
    ///
    /// Gaps left on fixtures, deliberately and visibly: JPY CPI (the OECD's
    /// Japanese series ends 2021-06 and e-Stat requires a registered key), plus
    /// GDP, PMI, employment and retail for all seven. PMI is licensed everywhere,
    /// exactly as it is for USD.
    /// </summary>
    public static readonly IndicatorSourceSeed[] ReleaseSources =
    [
        // ── Policy rates: BIS WS_CBPOL, one dataflow for every central bank ──
        // Monthly, end of period, already a level, so no transform. The heaviest
        // factor in the Forex profile (weight 31) made real for all seven
        // currencies by a single integration.
        new("POLICY_RATE", "EUR", DataSource.Bis, "XM", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "GBP", DataSource.Bis, "GB", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "JPY", DataSource.Bis, "JP", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "AUD", DataSource.Bis, "AU", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "CHF", DataSource.Bis, "CH", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "CAD", DataSource.Bis, "CA", SeriesTransform.Level, SyncCadence.Monthly),
        new("POLICY_RATE", "NZD", DataSource.Bis, "NZ", SeriesTransform.Level, SyncCadence.Monthly),

        // ── CPI: split by which provider is actually current ──
        // Eurostat's ECOICOP ver.2 dataset carries the euro area and Switzerland;
        // the OECD's national-CPI series carry the other four. Neither covers all
        // six, which is the only reason there are two clients here.
        //
        // EA21, not EA20: the euro area became 21 members and EA20 is now a
        // legacy aggregate. It still publishes today, but so did prc_hicp_manr
        // right up until it did not.
        new("CPI_YOY", "EUR", DataSource.Eurostat, "hicp:EA21", SeriesTransform.Level, SyncCadence.Monthly),
        new("CPI_YOY", "CHF", DataSource.Eurostat, "hicp:CH", SeriesTransform.Level, SyncCadence.Monthly),
        new("CPI_YOY", "GBP", DataSource.Oecd, "cpi:GBR.M", SeriesTransform.Level, SyncCadence.Monthly),
        new("CPI_YOY", "AUD", DataSource.Oecd, "cpi:AUS.M", SeriesTransform.Level, SyncCadence.Monthly),
        new("CPI_YOY", "CAD", DataSource.Oecd, "cpi:CAN.M", SeriesTransform.Level, SyncCadence.Monthly),
        // New Zealand publishes CPI quarterly — hence the Q key and the cadence.
        new("CPI_YOY", "NZD", DataSource.Oecd, "cpi:NZL.Q", SeriesTransform.Level, SyncCadence.Quarterly),

        // ── GDP: quarterly output growth, one OECD dataflow for seven ──
        // USD stays on FRED (GDPC1 → PoP percent), the same split CPI uses: the
        // BEA publishes weeks ahead of the OECD's copy, and both are already
        // quarter-on-quarter percent so the units match across the differential.
        //
        // Area codes probed live 2026-08-14. The euro area is "EA" in this
        // dataflow — NOT the "EA20" of the confidence datasets nor the "EA21" of
        // Eurostat's HICP. Three aggregates, three spellings, one currency; a
        // copied code from the block above would have returned an empty
        // selection, which the client turns into "no records" rather than an
        // error.
        //
        // Newest quarter at the probe: USA/EA/CAN 2026-Q2, the rest 2026-Q1.
        // EA read +0.44% where Eurostat's namq_10_gdp read +0.4% for the same
        // quarter — an independent publication of the same number.
        new("GDP_QOQ", "EUR", DataSource.Oecd, "gdp:EA", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "GBP", DataSource.Oecd, "gdp:GBR", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "JPY", DataSource.Oecd, "gdp:JPN", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "AUD", DataSource.Oecd, "gdp:AUS", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "CAD", DataSource.Oecd, "gdp:CAN", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "CHF", DataSource.Oecd, "gdp:CHE", SeriesTransform.Level, SyncCadence.Quarterly),
        new("GDP_QOQ", "NZD", DataSource.Oecd, "gdp:NZL", SeriesTransform.Level, SyncCadence.Quarterly),

        // ── CLAIMS: US initial jobless claims, the fastest labour reading ──
        // IC4WSA, the four-week moving average, NOT the raw weekly ICSA. The
        // weekly print swings on a single state's holiday processing; the average
        // is what the release itself leads with and what the level component can
        // rank without treating noise as a turn.
        //
        // Thousands, not Level: FRED ships this as PEOPLE (199,000), while the
        // indicator's bands and label are written in thousands like every other
        // headcount in the model. Caught by the first real sync — the fixture
        // said 199 and the live feed said 199000, which is exactly the class of
        // mismatch a fixture cannot catch on its own.
        new("JOBLESS_CLAIMS", "USD", DataSource.Fred, "IC4WSA", SeriesTransform.Thousands, SyncCadence.Weekly, 5),

        // ── Labour: harmonised unemployment rate ──
        // The rate, not payrolls. Payrolls carry their signal in the surprise
        // against consensus, which no free provider publishes — the same wall
        // that forced engine v2.0.0. The rate is comparable across countries,
        // monthly everywhere, and inverted (higher unemployment weakens the
        // currency) by the indicator's own CurrencyDirection.
        //
        // Japan is current here even though its OECD CPI died in 2021, which is
        // what makes this the single largest gain for USDJPY.
        new("UNEMPLOYMENT", "EUR", DataSource.Eurostat, "unemployment:EA21", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "CHF", DataSource.Eurostat, "unemployment:CH", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "GBP", DataSource.Oecd, "unemployment:GBR", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "JPY", DataSource.Oecd, "unemployment:JPN", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "AUD", DataSource.Oecd, "unemployment:AUS", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "CAD", DataSource.Oecd, "unemployment:CAN", SeriesTransform.Level, SyncCadence.Monthly),
        new("UNEMPLOYMENT", "USD", DataSource.Oecd, "unemployment:USA", SeriesTransform.Level, SyncCadence.Monthly),

        // NZD is absent on purpose: New Zealand publishes labour force data
        // quarterly only, and a quarterly series cannot reach the 12 readings the
        // level component needs inside the 500-day load window. It would score on
        // direction alone — see the GDP reasoning in docs/architecture.md.

        // ── COT: net non-commercial positioning, CFTC legacy futures-only (C4) ──
        // One futures contract per currency; USD reads through the ICE dollar
        // index contract, where net-long specs are net-long the DOLLAR — which is
        // what makes the differential meaningful on every USD pair.
        //
        // Names are EXACT market_and_exchange_names values, verified live
        // 2026-08-09. Exactness is load-bearing: the CFTC renames contracts and
        // leaves the old name serving frozen rows ("U.S. DOLLAR INDEX - ICE
        // FUTURES U.S." died 2022-02; "USD INDEX - ICE FUTURES U.S." is current).
        new("COT_NET", "USD", DataSource.Cftc, "USD INDEX - ICE FUTURES U.S.", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "EUR", DataSource.Cftc, "EURO FX - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "GBP", DataSource.Cftc, "BRITISH POUND - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "JPY", DataSource.Cftc, "JAPANESE YEN - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "AUD", DataSource.Cftc, "AUSTRALIAN DOLLAR - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "CAD", DataSource.Cftc, "CANADIAN DOLLAR - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "CHF", DataSource.Cftc, "SWISS FRANC - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        new("COT_NET", "NZD", DataSource.Cftc, "NZ DOLLAR - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),

        // ── Asset-level COT: the contract IS the asset, not a currency leg ──
        // Stored under the asset's SYMBOL as the currency key; the loader keys
        // releases by (factor, code) without caring whether the code is a
        // currency, and PositioningContributor reads the symbol first. Probed
        // live 2026-08-10 — and the rename trap struck again: "E-MINI NASDAQ 100
        // STOCK INDEX" froze in 1999; the live contract is "NASDAQ MINI".
        new("COT_NET", "XAUUSD", DataSource.Cftc, "GOLD - COMMODITY EXCHANGE INC.", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        // Probed live 2026-08-22: 451 weekly reports back to 2018-01-02, current
        // to 2026-08-18. Full depth, unlike the WTI contracts, whose NYMEX
        // benchmark was truncated by the same February 2022 rename event.
        new("COT_NET", "XAGUSD", DataSource.Cftc, "SILVER - COMMODITY EXCHANGE INC.", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        // Moved off "NASDAQ MINI" to the consolidated series when SPX arrived,
        // for two reasons. Depth: 607 weekly reports back to 2015 against the
        // mini's 237, which the mini lost to the February 2022 rename. And
        // comparability: the two index assets are ranked side by side on the
        // board, so scoring one on a 4.5-year window and the other on 11.6 would
        // make their percentiles mean different things.
        //
        // The consolidated series is a BROADER measure — the e-mini plus the
        // micro on a common notional, not the e-mini alone. Probed 2026-08-23:
        // the two agree closely on the two most recent weeks (-10.4K vs -12.1K,
        // long share 47.07% vs 46.46%) but diverge on the third (-14.6K vs
        // -35.0K). Same sign throughout; the gap is the micro contract, which is
        // exactly the positioning the mini alone was missing.
        new("COT_NET", "NASDAQ", DataSource.Cftc, "NASDAQ-100 Consolidated - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),
        // The rename trap for a third time, and the reason every name here is
        // matched EXACTLY: "E-MINI S&P 500 STOCK INDEX" — the obvious guess, and
        // the name every older reference uses — froze on 2022-02-01 and still
        // answers with 370 rows of four-year-old positioning.
        //
        // "Consolidated" over the live "E-MINI S&P 500" because it spans that
        // rename: 607 weekly reports back to 2015 against the e-mini's 237. The
        // two agree on the current reading (-15.7K vs -10.6K, long share 48.6%
        // vs 49.1%), which is what makes the deeper one safe to prefer — unlike
        // crude oil, where the two candidate contracts disagreed on the SIGN.
        new("COT_NET", "SPX", DataSource.Cftc, "S&P 500 Consolidated - CHICAGO MERCANTILE EXCHANGE", SeriesTransform.Level, SyncCadence.Weekly, CftcPublicationLagDays),

        // ── TREND: daily closes, keyed by asset symbol like asset-level COT ──
        // ECB reference rates are euro-quoted, so every non-euro pair is a Ratio
        // of two keys. FRED was rejected for this job by the probe: its DEX*
        // pairs ship on the H.10's weekly cycle, up to ten days stale — fatal
        // for a 3-day average. NASDAQ100 on FRED is genuinely daily.
        //
        // XAUUSD and DXY have no trend source and no row: FRED's LBMA gold
        // series were withdrawn (licensing), and the Fed broad index is the
        // same weekly H.10 problem. An honest gap, like metals COT was until C4.
        new("TREND", "EURUSD", DataSource.Ecb, "D.USD.EUR.SP00.A", SeriesTransform.Level, SyncCadence.Daily),
        new("TREND", "GBPUSD", DataSource.Ecb, "D.USD.EUR.SP00.A,D.GBP.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "USDJPY", DataSource.Ecb, "D.JPY.EUR.SP00.A,D.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "AUDUSD", DataSource.Ecb, "D.USD.EUR.SP00.A,D.AUD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "NZDUSD", DataSource.Ecb, "D.USD.EUR.SP00.A,D.NZD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "USDCAD", DataSource.Ecb, "D.CAD.EUR.SP00.A,D.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "USDCHF", DataSource.Ecb, "D.CHF.EUR.SP00.A,D.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Daily),
        new("TREND", "NASDAQ", DataSource.Fred, "NASDAQ100", SeriesTransform.Level, SyncCadence.Daily),
        // FRED's SP500 keeps a rolling TEN YEARS — S&P restricts redistribution,
        // so the series is truncated rather than discontinued. Ample for a
        // 14-day average; the reason seasonality below uses a different source.
        new("TREND", "SPX", DataSource.Fred, "SP500", SeriesTransform.Level, SyncCadence.Daily),
        // Gold reads GLD, a LABELLED PROXY — no free provider carries spot gold
        // history (see AlphaVantageClient for the probe trail and the measured
        // 0.9999 agreement on 14-day averages). Because the printed number is
        // roughly a tenth of spot, every surface that shows it names the source.
        new("TREND", "XAUUSD", DataSource.AlphaVantage, "GLD", SeriesTransform.Level, SyncCadence.Daily),
        // SLV for the same reason GLD was accepted: a PHYSICALLY BACKED trust,
        // so its price is the metal plus a slow fee drag rather than a futures
        // roll. Only the 3d/14d crossover is read, and a constant drag cannot
        // move a crossover. Current to 2026-08-21 at the probe.
        new("TREND", "XAGUSD", DataSource.AlphaVantage, "SLV", SeriesTransform.Level, SyncCadence.Daily),

        // ── MONTHLY_CLOSE: two decades of month-end closes for /seasonality ──
        // Every provider here reaches back far enough to make a hit rate mean
        // something: the ECB to 1999 (331 months) and Alpha Vantage's monthly
        // series to 2004 (261). Probed 2026-08-13.
        //
        // DXY appears even though it has no daily TREND row: the Fed's weekly
        // H.10 publication is fatal to a 3-day average and irrelevant to a
        // month-end one.
        new("MONTHLY_CLOSE", "EURUSD", DataSource.Ecb, "M.USD.EUR.SP00.A", SeriesTransform.Level, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "GBPUSD", DataSource.Ecb, "M.USD.EUR.SP00.A,M.GBP.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "USDJPY", DataSource.Ecb, "M.JPY.EUR.SP00.A,M.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "AUDUSD", DataSource.Ecb, "M.USD.EUR.SP00.A,M.AUD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "NZDUSD", DataSource.Ecb, "M.USD.EUR.SP00.A,M.NZD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "USDCAD", DataSource.Ecb, "M.CAD.EUR.SP00.A,M.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "USDCHF", DataSource.Ecb, "M.CHF.EUR.SP00.A,M.USD.EUR.SP00.A", SeriesTransform.Ratio, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "XAUUSD", DataSource.AlphaVantage, "monthly:GLD", SeriesTransform.Level, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "XAGUSD", DataSource.AlphaVantage, "monthly:SLV", SeriesTransform.Level, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "NASDAQ", DataSource.Fred, "NASDAQ100", SeriesTransform.LevelMonthly, SyncCadence.Monthly),
        // SPY, not FRED's SP500: the seasonality screen exists to show that a
        // ten-year window manufactures patterns, so sourcing it FROM a ten-year
        // window would be self-defeating. The ETF's monthly series reaches 1999
        // (321 months) against SP500's 120.
        new("MONTHLY_CLOSE", "SPX", DataSource.AlphaVantage, "monthly:SPY", SeriesTransform.Level, SyncCadence.Monthly),
        new("MONTHLY_CLOSE", "DXY", DataSource.Fred, "DTWEXBGS", SeriesTransform.LevelMonthly, SyncCadence.Monthly)
    ];

    /// <summary>
    /// Cadence is a property of the SOURCE, not of the transform: POLICY_RATE is
    /// resampled to month-end for scoring but FRED republishes DFEDTARU every
    /// business day, so it is polled daily. DXY is the inverse and the reason
    /// this distinction exists: daily observations, weekly publication.
    /// </summary>
    private static readonly Dictionary<string, SyncCadence> UsdCadence = new(StringComparer.Ordinal)
    {
        ["POLICY_RATE"] = SyncCadence.Daily,
        ["CPI_YOY"] = SyncCadence.Monthly,
        ["NFP"] = SyncCadence.Monthly,
        ["RETAIL_MOM"] = SyncCadence.Monthly,
        ["PMI_MFG"] = SyncCadence.Monthly,
        ["GDP_QOQ"] = SyncCadence.Quarterly
    };

    /// <summary>The C3a USD mappings, expressed in the same shape as the C3b ones.</summary>
    public static IEnumerable<IndicatorSourceSeed> UsdReleaseSources() =>
        UsdProviderMap.Select(kv => new IndicatorSourceSeed(
            kv.Key, "USD", DataSource.Fred, kv.Value.Series, kv.Value.Transform,
            UsdCadence.TryGetValue(kv.Key, out var cadence) ? cadence : SyncCadence.Monthly));

    /// <summary>Every provider-backed release source, USD and non-USD alike.</summary>
    public static IEnumerable<IndicatorSourceSeed> AllReleaseSources() =>
        UsdReleaseSources().Concat(ReleaseSources);

    public static List<Asset> Assets() =>
    [
        A("XAUUSD", Market.Metals, 1, L("Алт", "Gold"), ("USD", -1)),
        // Silver joins Metals with no profile change: its macro drivers ARE
        // gold's — real yields, the dollar, policy rates and inflation — which
        // is the whole reason a market-level profile exists.
        A("XAGUSD", Market.Metals, 11, L("Мөнгө", "Silver"), ("USD", -1)),
        A("EURUSD", Market.Forex, 2, L("Евро / АНУ доллар", "Euro / US Dollar"), ("EUR", 1), ("USD", -1)),
        A("GBPUSD", Market.Forex, 3, L("Фунт / АНУ доллар", "British Pound / US Dollar"), ("GBP", 1), ("USD", -1)),
        A("USDJPY", Market.Forex, 4, L("АНУ доллар / Иен", "US Dollar / Japanese Yen"), ("USD", 1), ("JPY", -1)),
        A("AUDUSD", Market.Forex, 5, L("Австрали доллар / АНУ доллар", "Australian Dollar / US Dollar"), ("AUD", 1), ("USD", -1)),
        A("USDCHF", Market.Forex, 6, L("АНУ доллар / Швейцар франк", "US Dollar / Swiss Franc"), ("USD", 1), ("CHF", -1)),
        A("USDCAD", Market.Forex, 7, L("АНУ доллар / Канад доллар", "US Dollar / Canadian Dollar"), ("USD", 1), ("CAD", -1)),
        A("NZDUSD", Market.Forex, 8, L("Шинэ Зеланд доллар / АНУ доллар", "New Zealand Dollar / US Dollar"), ("NZD", 1), ("USD", -1)),
        A("DXY", Market.DollarIndex, 9, L("АНУ долларын индекс", "US Dollar Index"), ("USD", 1)),
        // Exposure here means "which economy drives this", not "quote currency" —
        // the Index profile's polarity carries the sign.
        A("NASDAQ", Market.Indices, 10, L("Nasdaq 100", "Nasdaq 100"), ("USD", 1)),
        A("SPX", Market.Indices, 12, L("S&P 500", "S&P 500"), ("USD", 1)),
    ];

    private static Asset A(string symbol, Market market, int order, LocalizedText name,
        params (string Currency, short Direction)[] exposures)
    {
        var asset = new Asset
        {
            Id = Id($"asset:{symbol}"),
            Symbol = symbol,
            Market = market,
            DisplayOrder = order,
            Name = name,
            IsActive = true
        };

        foreach (var (currency, direction) in exposures)
        {
            asset.Exposures.Add(new AssetCurrencyExposure
            {
                Id = Id($"exposure:{symbol}:{currency}"),
                AssetId = asset.Id,
                CurrencyCode = currency,
                Direction = direction
            });
        }

        return asset;
    }

    public static List<MarketSeries> Series() =>
    [
        new()
        {
            Id = Id("series:DXY"),
            Code = "DXY",
            FactorCode = FactorCodes.Dxy,
            Unit = IndicatorUnit.Index,
            Frequency = SeriesFrequency.Daily,
            // Fed H.10 ships weekly however often DTWEXBGS is observed.
            Cadence = SyncCadence.Weekly,
            // 14, not 10: observations are daily but the Fed's H.10 release ships
            // WEEKLY — Monday, carrying data through the previous Friday. The
            // worst REGULAR case is therefore a Friday observation that stays the
            // newest one until the Monday ten-plus days later, and a Monday
            // federal holiday adds another day on top. 10 looked generous and
            // still expired every Sunday night; it silently voided the DXY factor
            // for all of forex and metals on 2026-08-10 (coverage 1.00 → 0.885)
            // before anything else pointed at it. Two full publication cycles is
            // the honest floor for a weekly release.
            MaxAgeDays = 14,
            // Fed broad trade-weighted dollar. A different base than the ICE
            // index, which does not matter: percentile normalization is
            // scale-invariant, so swapping the synthetic series for this one
            // changes the label but not the score.
            ProviderSeriesId = "DTWEXBGS",
            // Named for what it actually is. "US Dollar Index" alone reads as the
            // ICE DXY, which sits near 99 while this sits near 120 — the score is
            // identical either way, but the number is not, and a reader comparing
            // it to their own chart would conclude the data is broken.
            Name = L("АНУ долларын өргөн индекс (Fed)", "US Dollar Index (Fed broad)"),
            ScaleNote = L("Fed broad index", "Fed broad"),
            Description = L(
                "Fed-ийн худалдааны жингээр тооцсон өргөн долларын индекс. Суурь: 2006 он = 100. ICE DXY-ээс өөр сагс, суурьтай тул тоог нь шууд харьцуулахгүй. Оноог өөрийн түүхэнд эзлэх percentile-аар тооцно.",
                "The Federal Reserve's broad trade-weighted dollar index, 2006 = 100. The ICE DXY on a trading platform (~99) uses a different basket and base, so the numbers do not match. Scoring is by percentile and therefore scale-invariant.")
        },
        new()
        {
            Id = Id("series:US10Y_REAL"),
            Code = "US10Y_REAL",
            FactorCode = FactorCodes.Yield,
            Unit = IndicatorUnit.Percent,
            Frequency = SeriesFrequency.Daily,
            Cadence = SyncCadence.Daily,
            MaxAgeDays = 5,
            // 10Y TIPS yield: FRED publishes real yield directly, which removes
            // the nominal-minus-breakeven derivation from scoring-spec.md §4.3.
            ProviderSeriesId = "DFII10",
            Name = L("АНУ-ын 10 жилийн бодит өгөөж", "US 10Y Real Yield"),
            Description = L("Өгөгдөл татах үед нэрлэсэн өгөөжөөс breakeven инфляцийг хасаж тооцно.", "Computed at ingestion and stored.")
        }
    ];
}
