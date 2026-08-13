'use client';

import type { ReactNode } from 'react';
import { CommandPalette, type SearchItem } from './command-palette';
import { LocaleSwitcher } from './locale-switcher';
import { ThemeToggle } from '@/components/theme/theme-toggle';

export function Topbar({
  searchItems,
  onOpenMobileNav,
  mobileNavIcon,
  account,
}: {
  searchItems: SearchItem[];
  onOpenMobileNav: () => void;
  mobileNavIcon: ReactNode;
  /** Rendered on the server — this bar is a client component and cannot read cookies. */
  account: ReactNode;
}) {
  return (
    <header className="sticky top-0 z-30 flex h-14 items-center gap-3 border-b border-line bg-canvas/95 px-5 backdrop-blur-sm sm:px-8">
      <button
        type="button"
        onClick={onOpenMobileNav}
        className="rounded-md p-1.5 text-fg-muted transition-ui hover:bg-surface-2 hover:text-fg lg:hidden"
        aria-label="Menu"
      >
        {mobileNavIcon}
      </button>

      <CommandPalette items={searchItems} />

      <div className="ml-auto flex shrink-0 items-center gap-2">
        <LocaleSwitcher />
        <ThemeToggle />

        {account}
      </div>
    </header>
  );
}
