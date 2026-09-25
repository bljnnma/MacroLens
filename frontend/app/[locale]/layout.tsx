import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import { notFound } from 'next/navigation';
import { NextIntlClientProvider } from 'next-intl';
import { getMessages, setRequestLocale } from 'next-intl/server';
import { Inter, JetBrains_Mono, Montserrat } from 'next/font/google';

import { routing, type Locale } from '@/i18n/routing';
import { AppShell } from '@/components/layout/app-shell';
import { ThemeProvider } from '@/components/theme/theme-provider';
import { ThemeScript } from '@/components/theme/theme-script';
import '../globals.css';

// Cyrillic subsets are mandatory, not optional — and it takes BOTH of them.
// Google's base "cyrillic" split stops at U+045F, which covers Russian and
// leaves out the two letters Mongolian cannot be written without: Ө (U+04E8)
// and Ү (U+04AE) live in "cyrillic-ext". With only the base subset those two
// glyphs silently fall back to the system font, so every Mongolian word
// containing them rendered with two faces mixed mid-word. Adding Montserrat is
// what surfaced this; Inter had shipped that way from the start.
const inter = Inter({
  subsets: ['latin', 'cyrillic', 'cyrillic-ext'],
  variable: '--font-inter',
  display: 'swap',
});

// Headings only — the token stack in globals.css decides where it applies.
// Self-hosted at build time via next/font: no runtime request to Google, no
// layout shift, and the same subset rule as Inter for the same reason.
const montserrat = Montserrat({
  subsets: ['latin', 'cyrillic', 'cyrillic-ext'],
  variable: '--font-montserrat',
  display: 'swap',
});

const jetbrains = JetBrains_Mono({
  subsets: ['latin'],
  variable: '--font-mono-jb',
  display: 'swap',
  weight: ['400', '500'],
});

export const metadata: Metadata = {
  title: 'MacroScore — Макро шинжилгээний платформ',
  description:
    'Хамгийн хүчтэй ба сул хөрөнгийг ил тод макро эдийн засгийн оноогоор олоорой.',
};

export function generateStaticParams() {
  return routing.locales.map((locale) => ({ locale }));
}

export default async function LocaleLayout({
  children,
  params,
}: {
  children: ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;

  if (!routing.locales.includes(locale as Locale)) {
    notFound();
  }

  setRequestLocale(locale);
  const messages = await getMessages();

  return (
    // suppressHydrationWarning: ThemeScript mutates data-theme before React
    // hydrates, which is the whole point — React must not "correct" it.
    <html
      lang={locale}
      className={`${inter.variable} ${montserrat.variable} ${jetbrains.variable}`}
      suppressHydrationWarning
    >
      <head>
        <ThemeScript />
      </head>
      <body className="bg-canvas text-fg antialiased">
        <ThemeProvider>
          <NextIntlClientProvider messages={messages}>
            <AppShell>{children}</AppShell>
          </NextIntlClientProvider>
        </ThemeProvider>
      </body>
    </html>
  );
}
