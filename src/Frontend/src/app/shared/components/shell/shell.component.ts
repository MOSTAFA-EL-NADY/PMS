import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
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
  }
}
