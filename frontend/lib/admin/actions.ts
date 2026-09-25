'use server';

import { revalidatePath } from 'next/cache';
import { apiRunSync } from '@/lib/data/admin';
import { ApiError } from '@/lib/data/client';
import type { SyncTickResultView } from '@/lib/data/types';

/**
 * Manual scheduler run.
 *
 * A Server Action rather than a client fetch for two reasons: the bearer token
 * stays in the httpOnly cookie and never reaches the browser, and Next verifies
 * the request origin on an action, so the button cannot be pressed from another
 * site.
 */

export interface RunSyncState {
  /** A message key, resolved to mn/en by the panel. Never a raw API string. */
  error?: 'forbidden' | 'unauthenticated' | 'unavailable';
  result?: SyncTickResultView;
  /** Distinguishes "never run" from "ran and changed nothing". */
  ranAt?: string;
}

export async function runSyncAction(
  _previous: RunSyncState,
  form: FormData
): Promise<RunSyncState> {
  const locale = (form.get('locale') as string | null) ?? 'mn';

  try {
    const result = await apiRunSync(locale);

    // The tick may have written scores; the pages that show them are cached.
    // Revalidating the layout rather than one route because a scoring run
    // touches the dashboard, the heatmap and every asset page at once.
    revalidatePath('/', 'layout');

    return { result, ranAt: result.ranAt };
  } catch (error) {
    if (error instanceof ApiError) {
      if (error.status === 401) return { error: 'unauthenticated' };
      if (error.status === 403) return { error: 'forbidden' };
    }
    return { error: 'unavailable' };
  }
}
