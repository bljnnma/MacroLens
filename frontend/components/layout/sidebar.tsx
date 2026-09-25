'use client';

import { useState } from 'react';
import { useTranslations } from 'next-intl';
import {
  BookOpen,
  CalendarClock,
  CalendarRange,
  Calculator,
  ChevronDown,
  Clock,
  Gauge,
  Grid3x3,
  LayoutDashboard,
  LineChart,
  NotebookPen,
  Scale,
  Settings,
  TrendingUp,
} from 'lucide-react';
import { Link, usePathname } from '@/i18n/routing';
import { cn } from '@/lib/utils';
import type { EngineStatus } from './shell-frame';

// The three factor drill-downs live under one parent: they all read the
// market's own data (positioning, price, calendar), not macro releases, so
// "market analysis" is the honest umbrella — and eleven flat rows had stopped
// scanning as a list.
const ANALYSIS = [
  { key: 'cot', href: '/cot', icon: Scale },
  { key: 'trend', href: '/trend', icon: TrendingUp },
  { key: 'seasonality', href: '/seasonality', icon: CalendarRange },
] as const;

const NAV = [
  { key: 'dashboard', href: '/', icon: LayoutDashboard },
  { key: 'markets', href: '/markets', icon: LineChart },
  { key: 'heatmap', href: '/heatmap', icon: Grid3x3 },
  // The analysis group renders here, between the heatmap it drills into and
  // the journal.
  // The journal sits with the market screens rather than under Data: it is
  // something the trader visits every day, not a reference table.
  { key: 'journal', href: '/journal', icon: NotebookPen },
  { key: 'calendar', href: '/calendar', icon: CalendarClock },
  { key: 'sessions', href: '/sessions', icon: Clock },
  { key: 'simulator', href: '/simulator', icon: Calculator },
  { key: 'indicators', href: '/indicators', icon: BookOpen },
] as const;

const DOT: Record<EngineStatus['freshness'], string> = {
  fresh: 'bg-pos',
  aging: 'bg-warn',
  stale: 'bg-neg',
};

export function Sidebar({
  engine,
  onNavigate,
  forceExpanded = false,
}: {
  engine: EngineStatus;
  onNavigate?: () => void;
  forceExpanded?: boolean;
}) {
  const t = useTranslations();
  const pathname = usePathname();
  const expanded = forceExpanded ? 'flex' : 'hidden xl:flex';
  const expandedInline = forceExpanded ? 'inline' : 'hidden xl:inline';

  const isActive = (href: string) =>
    href === '/' ? pathname === '/' : pathname.startsWith(href);

  const analysisActive = ANALYSIS.some((a) => isActive(a.href));

  // null = "the user has not touched it": follow the route, so landing on
  // /cot opens the group and navigating away lets it close. A boolean means
  // the user clicked the parent, and their choice then outranks the route.
  const [analysisToggled, setAnalysisToggled] = useState<boolean | null>(null);
  const analysisOpen = analysisToggled ?? analysisActive;

  const itemClass = (active: boolean) =>
    cn(
      'relative flex items-center gap-3 rounded-lg px-2.5 py-2 text-[13px] font-medium transition-ui',
      active ? 'bg-accent/10 text-accent' : 'text-fg-muted hover:bg-surface-2 hover:text-fg'
    );

  const activeBar = <span className="absolute inset-y-1.5 left-0 w-0.5 rounded-full bg-accent" aria-hidden />;

  return (
    <div className="flex h-full flex-col border-r border-line bg-surface">
      <div className="flex h-14 items-center gap-2.5 border-b border-line px-4 xl:px-5">
        <div className="flex size-7 shrink-0 items-center justify-center rounded-md bg-accent/15 text-accent">
          <span className="text-[13px] font-bold">M</span>
        </div>
        <span className={cn('text-[14px] font-semibold tracking-tight', expandedInline)}>
          {t('brand.name')}
        </span>
      </div>

      <nav className="flex-1 space-y-1 p-2 xl:p-3">
        <p
          className={cn(
            'px-2 pb-1 pt-2 text-[10px] font-semibold uppercase tracking-widest text-fg-subtle',
            expanded
          )}
        >
          {t('nav.sectionMain')}
        </p>
        {NAV.map(({ key, href, icon: Icon }) => {
          const active = isActive(href);
          const item = (
            <Link
              key={key}
              href={href}
              onClick={onNavigate}
              title={t(`nav.${key}`)}
              className={itemClass(active)}
            >
              {active && activeBar}
              <Icon className="size-4 shrink-0" aria-hidden />
              <span className={cn('truncate', expandedInline)}>{t(`nav.${key}`)}</span>
            </Link>
          );

          if (key !== 'heatmap') return item;

          // The analysis group renders right after the heatmap it drills into.
          return (
            <div key="heatmap-and-analysis" className="space-y-1">
              {item}

              {/* Expanded rail (xl, or the mobile drawer): a real collapsible
                  group. The parent is a toggle, not a link — it has no page of
                  its own to go to. */}
              <div className={cn(forceExpanded ? 'block' : 'hidden xl:block', 'space-y-1')}>
                <button
                  type="button"
                  onClick={() => setAnalysisToggled(!analysisOpen)}
                  aria-expanded={analysisOpen}
                  className={cn(itemClass(analysisActive && !analysisOpen), 'w-full')}
                >
                  {analysisActive && !analysisOpen && activeBar}
                  <Gauge className="size-4 shrink-0" aria-hidden />
                  <span className="flex-1 truncate text-left">{t('nav.analysis')}</span>
                  <ChevronDown
                    className={cn('size-3.5 shrink-0 transition-transform', analysisOpen && 'rotate-180')}
                    aria-hidden
                  />
                </button>
                {analysisOpen &&
                  ANALYSIS.map(({ key: k, href: h, icon: I }) => {
                    const childActive = isActive(h);
                    return (
                      <Link
                        key={k}
                        href={h}
                        onClick={onNavigate}
                        title={t(`nav.${k}`)}
                        className={cn(itemClass(childActive), 'ml-4 border-l border-line pl-3')}
                      >
                        {childActive && activeBar}
                        <I className="size-4 shrink-0" aria-hidden />
                        <span className="truncate">{t(`nav.${k}`)}</span>
                      </Link>
                    );
                  })}
              </div>

              {/* Icon-only rail (below xl): no room to nest, so the three
                  children stay flat — a hidden submenu behind an icon toggle
                  would just bury three screens. */}
              {!forceExpanded &&
                ANALYSIS.map(({ key: k, href: h, icon: I }) => {
                  const childActive = isActive(h);
                  return (
                    <Link
                      key={k}
                      href={h}
                      onClick={onNavigate}
                      title={t(`nav.${k}`)}
                      className={cn(itemClass(childActive), 'xl:hidden')}
                    >
                      {childActive && activeBar}
                      <I className="size-4 shrink-0" aria-hidden />
                    </Link>
                  );
                })}
            </div>
          );
        })}

        <div className="pt-3">
          <Link
            href="/settings"
            onClick={onNavigate}
            title={t('nav.settings')}
            className={itemClass(isActive('/settings'))}
          >
            {isActive('/settings') && activeBar}
            <Settings className="size-4 shrink-0" aria-hidden />
            <span className={cn('truncate', expandedInline)}>{t('nav.settings')}</span>
          </Link>
        </div>
      </nav>

      {/* Staleness is never hidden: this sits in peripheral vision on every page. */}
      <div className="p-2 xl:p-3">
        <div
          className={cn(
            'rounded-lg border border-line bg-canvas p-3',
            forceExpanded ? '' : 'xl:block hidden'
          )}
        >
          <div className="flex items-center gap-2">
            <span className={cn('size-1.5 rounded-full', DOT[engine.freshness])} aria-hidden />
            <span className="text-[11px] font-medium uppercase tracking-wider text-fg-subtle">
              {t('engine.status')}
            </span>
          </div>
          <p className="mt-2 text-[13px] text-fg">{engine.updatedLabel}</p>
          <p data-numeric className="mt-0.5 font-mono text-[11px] text-fg-subtle">
            v{engine.version}
          </p>
        </div>
        <div className={cn('flex justify-center py-2', forceExpanded ? 'hidden' : 'xl:hidden')}>
          <span className={cn('size-2 rounded-full', DOT[engine.freshness])} title={engine.updatedLabel} />
        </div>
      </div>
    </div>
  );
}
