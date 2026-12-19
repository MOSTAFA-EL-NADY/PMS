import { Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { TopbarComponent } from '../topbar/topbar.component';
import { SidebarComponent } from '../sidebar/sidebar.component';
import { ParticleCanvasComponent } from '../particle-canvas/particle-canvas.component';
import { OfflineSalesService } from '../../../core/offline/offline-sales.service';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, TopbarComponent, SidebarComponent, ParticleCanvasComponent],
  template: `
    <app-particle-canvas />
    <app-topbar />
    <div class="app-body">
      <app-sidebar />
      <main class="main">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [`
    .app-body { display: flex; min-height: 100vh; position: relative; z-index: 2; }
  `]
})
export class ShellComponent {
  constructor() {
    // Sales rung up offline sync from whichever screen is open once the API is reachable.
    void inject(OfflineSalesService).load();

    // The role or its permissions may have changed since this session signed in: reload them, and
    // leave a screen the user may no longer open. Offline, the cached permissions stay in use.
    const auth = inject(AuthService);
    const router = inject(Router);
    auth.refresh().subscribe({
      next: () => { if (!auth.canOpen(router.url)) router.navigateByUrl(auth.landingRoute()); },
      error: () => undefined,
    });
  }
}
