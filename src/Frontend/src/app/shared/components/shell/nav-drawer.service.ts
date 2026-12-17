import { Injectable, signal } from '@angular/core';

/** Whether the navigation drawer is open — only matters on phones, where the sidebar is hidden. */
@Injectable({ providedIn: 'root' })
export class NavDrawerService {
  readonly open = signal(false);
  toggle(): void { this.open.update(o => !o); }
  close(): void { this.open.set(false); }
}
