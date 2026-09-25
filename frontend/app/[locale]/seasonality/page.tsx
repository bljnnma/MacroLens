import { getTranslations, setRequestLocale } from 'next-intl/server';
import { AlertTriangle } from 'lucide-react';
import { Link } from '@/i18n/routing';
import { fetchSeasonality } from '@/lib/data';
import { PageHeader } from '@/components/data/section';
import { cn } from '@/lib/utils';

const FLAG: Record<string, string> = {
  EURUSD: '🇪🇺', GBPUSD: '🇬🇧', USDJPY: '🇯🇵', AUDUSD: '🇦🇺',
  NZDUSD: '🇳🇿', USDCAD: '🇨🇦', USDCHF: '🇨🇭', NASDAQ: '📈', SPX: '📊',
  XAUUSD: '🥇', XAGUSD: '🥈', DXY: '💵',
};

export default async function SeasonalityPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  setRequestLocale(locale);
  const t = await getTranslations('seasonality');

  const board = await fetchSeasonality(locale as never);
  const total = board.assets.reduce((sum, a) => sum + a.reliableMonths, 0);

  return (
    <div className="space-y-8">
      <PageHeader title={t('title')} subtitle={t('subtitle')} />

      {/* The headline finding, stated before the reader goes looking for
          patterns: across every asset and month, almost nothing survives. */}
      <p className="flex items-start gap-2.5 rounded-lg border border-warn/30 bg-warn/10 px-3.5 py-3 text-[13px] text-warn">
        <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden />
        <span>{t('headline', { reliable: total, total: board.assets.length * 12 })}</span>
      </p>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {board.assets.map((asset) => (
          <Link
            key={asset.symbol}
            href={`/seasonality/${asset.symbol.toLowerCase()}`}
            className="rounded-[12px] border border-line bg-surface p-4 transition-ui hover:border-line-strong hover:bg-surface-2/50"
          >
            <span className="flex items-center gap-2">
              <span className="text-[16px]" aria-hidden>
                {FLAG[asset.symbol] ?? '·'}
              </span>
              <span className="font-mono text-[14px] font-semibold text-fg">{asset.symbol}</span>
            </span>

            <div className="mt-3 flex items-baseline gap-1.5">
              <span
                data-numeric
                className={cn(
                  'text-[24px] font-semibold tabular-nums',
                  asset.reliableMonths > 0 ? 'text-fg' : 'text-fg-subtle'
                )}
              >
                {asset.reliableMonths}
              </span>
              <span className="text-[13px] text-fg-muted">/ 12</span>
            </div>
            <p className="mt-0.5 text-[11px] text-fg-subtle">{t('reliableMonths')}</p>

            <p className="mt-3 text-[11px] text-fg-subtle">
              {t('sample', { count: asset.sampleMonths })}
            </p>
          </Link>
        ))}
      </div>

      <div className="rounded-[12px] border border-line bg-surface p-5">
        <h2 className="text-[13px] font-semibold uppercase tracking-wider text-fg-subtle">
          {t('aboutTitle')}
        </h2>
        <p className="mt-2 max-w-[720px] text-[13px] leading-relaxed text-fg-muted">
          {t('aboutBody')}
        </p>
      </div>
    </div>
  );
}
