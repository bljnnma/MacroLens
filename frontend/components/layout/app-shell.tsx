import type { ReactNode } from 'react';
import { getLocale } from 'next-intl/server';
import { fetchMarketSnapshot, fetchMeta, fetchRankedAssets } from '@/lib/data';
import { formatRelativeTime } from '@/lib/format';
import type { Locale } from '@/lib/mock/types';
import { AccountMenu } from '@/components/auth/account-menu';
import { ShellFrame } from './shell-frame';

export async function AppShell({ children }: { children: ReactNode }) {
  const locale = (await getLocale()) as Locale;

  const [snapshot, assets, meta] = await Promise.all([
    fetchMarketSnapshot(locale),
    fetchRankedAssets(locale),
    fetchMeta(locale),
  ]);

  const now = new Date();

  // Freshness drives this product's credibility, so it is computed once here
  // and pinned into the sidebar rather than fetched per page.
  //
  // Thresholds follow the fastest feed, which is DAILY — not continuous. The
  // first version aged after 60 minutes and went stale after 24 hours, which
  // meant the dot could only be green inside the first hour of the UTC day
  // (releases are stamped at period end, i.e. midnight) and was amber the rest
  // of the time regardless of whether anything was wrong. An indicator that is
  // always amber says nothing.
  //
  // 96 hours rather than 48 because a weekend has to pass without turning red:
  // on a Monday morning, Friday's close IS the newest close that exists, and
  // calling correct data stale trains the reader to ignore the dot.
  const ageHours = (now.getTime() - new Date(snapshot.dataAsOf).getTime()) / 3_600_000;
  const freshness = ageHours > 96 ? 'stale' : ageHours > 36 ? 'aging' : 'fresh';

  return (
    <ShellFrame
      engine={{
        updatedLabel: formatRelativeTime(snapshot.dataAsOf, now, locale),
        // From the API, not a constant: this read `1.0.0` while the engine had
        // shipped 2.2.0, so the one number on screen whose whole job is to say
        // which scoring rules produced these figures was wrong on every page.
        version: meta.engineVersion,
        freshness,
      }}
      searchItems={assets.map((a) => ({
        symbol: a.symbol,
        name: a.name,
        score: a.score,
        bias: a.bias,
      }))}
      account={<AccountMenu />}
    >
      {children}
    </ShellFrame>
  );
}
