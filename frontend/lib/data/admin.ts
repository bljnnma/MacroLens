import { ApiError, apiGetPrivate, apiPostPrivate } from './client';
import type { CurrentUserView, SyncStatusView, SyncTickResultView } from './types';

/**
 * Admin and identity reads.
 *
 * Separate from `api.ts` because everything here is private: no entry may use
 * the shared fetch cache, and every one requires a bearer token. Keeping them
 * apart means a future `revalidate` cannot be added to one of these by reflex.
 */

/**
 * The signed-in user, or null when there is no session.
 *
 * Null rather than a throw for the unauthenticated case: the shell renders for
 * guests too, and "nobody is signed in" is an ordinary state, not a fault. A
 * 403 is left to throw — that would mean the endpoint's own policy rejected a
 * real session, which is a fault.
 */
export async function apiMe(locale: string): Promise<CurrentUserView | null> {
  try {
    return await apiGetPrivate<CurrentUserView>('/api/v1/me', { locale });
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null;
    throw error;
  }
}

export async function apiSyncStatus(locale: string) {
  return apiGetPrivate<SyncStatusView>('/api/v1/admin/sync/status', { locale });
}

/**
 * One scheduler tick, on demand.
 *
 * `force` skips the due check — the whole point of a manual run is to get an
 * answer now rather than at the next interval. The API runs the SAME code path
 * the background worker uses, under the same cluster-wide advisory lock, so a
 * button press during a scheduled tick is refused rather than overlapping.
 */
export async function apiRunSync(locale: string, force = true) {
  return apiPostPrivate<SyncTickResultView>('/api/v1/admin/sync/run', {
    locale,
    query: { force },
  });
}
