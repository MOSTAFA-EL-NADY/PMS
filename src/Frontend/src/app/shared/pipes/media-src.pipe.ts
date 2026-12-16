import { Pipe, PipeTransform, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { MediaService } from '../../core/media/media.service';

/**
 * `@if (p.imageUrl | mediaSrc | async; as src) { <img [src]="src"> }` — turns a stored media URL into
 * a displayable one, fetched with the user's token (see MediaService). Pure: the service hands back
 * the same observable for the same URL, so change detection doesn't refetch.
 */
@Pipe({ name: 'mediaSrc', standalone: true })
export class MediaSrcPipe implements PipeTransform {
  private media = inject(MediaService);
  transform(storedUrl: string | null | undefined): Observable<string | null> {
    return this.media.src(storedUrl);
  }
}
