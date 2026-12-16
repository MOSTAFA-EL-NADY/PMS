import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';

/**
 * Loads uploaded media for display. The API serves media only to signed-in users of the owning
 * tenant, so a plain `<img src>` (which sends no bearer token) can't fetch it: each image is read
 * through HttpClient — the auth interceptor attaches the token — and shown via a `blob:` URL.
 *
 * Each stored URL is fetched once per session and shared by every screen that shows it. The API
 * marks responses privately cacheable, so the browser can also answer a repeat fetch from its own
 * cache — which keeps already-seen pictures on the offline POS. A failed fetch (offline, deleted)
 * yields null and isn't cached, so it's retried the next time the image is shown.
 */
@Injectable({ providedIn: 'root' })
export class MediaService {
  private http = inject(HttpClient);
  private cache = new Map<string, Observable<string | null>>();
  private objectUrls = new Set<string>();

  /** A displayable `blob:` URL for a stored (root-relative) media URL, or null when there is none. */
  src(storedUrl: string | null | undefined): Observable<string | null> {
    if (!storedUrl) return of(null);

    let image = this.cache.get(storedUrl);
    if (!image) {
      image = this.http.get(`${environment.mediaBaseUrl}${storedUrl}`, { responseType: 'blob' }).pipe(
        map(blob => {
          const objectUrl = URL.createObjectURL(blob);
          this.objectUrls.add(objectUrl);
          return objectUrl;
        }),
        catchError(() => {
          this.cache.delete(storedUrl);
          return of(null);
        }),
        shareReplay(1),
      );
      this.cache.set(storedUrl, image);
    }
    return image;
  }

  /** Drops every loaded image — on sign-in/out, so one user's pictures never outlive their session. */
  clear(): void {
    for (const objectUrl of this.objectUrls) URL.revokeObjectURL(objectUrl);
    this.objectUrls.clear();
    this.cache.clear();
  }
}
