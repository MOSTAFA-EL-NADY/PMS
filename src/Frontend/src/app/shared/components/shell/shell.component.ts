import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { DesktopStatusService } from '../../../core/desktop/desktop-status.service';
import { canChangeData } from '../../../core/desktop/desktop.models';
import { LICENSE_WARNING_DAYS } from '../../../core/config/app-constants';
import { LOCALE_PIPES } from '../../pipes/locale-format.pipes';
import { AuthService } from '../../../core/auth/auth.service';
import { TopbarComponent } from '../topbar/topbar.component';
import { SidebarComponent } from '../sidebar/sidebar.component';
import { ParticleCanvasComponent } from '../particle-canvas/particle-canvas.component';
import { OfflineSalesService } from '../../../core/offline/offline-sales.service';

const MS_PER_DAY = 24 * 60 * 60 * 1000;

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, TopbarComponent, SidebarComponent, ParticleCanvasComponent, TranslocoDirective, ...LOCALE_PIPES],
  template: `
    <!-- Not a plain #main link: with <base href> it would leave the screen. -->
    <a class="skip-link" href="#main" (click)="$event.preventDefault(); main.focus()" *transloco="let t">{{ t('common.skipToContent') }}</a>
    <app-particle-canvas />
    <app-topbar />
    @if (licenseNotice(); as notice) {
      <div class="license-banner" [class.blocked]="notice.blocked" role="status" *transloco="let t" data-testid="license-banner">
        <span>{{ notice.blocked ? t('desktop.license.bannerBlocked') : t('desktop.license.bannerTrial', { date: (notice.endsAt | appDate) }) }}</span>
        @if (canManageLicense) { <a routerLink="/settings" class="banner-link">{{ t('desktop.license.bannerAction') }}</a> }
      </div>
    }
    <div class="app-body">
      <app-sidebar />
      <main class="main" id="main" #main tabindex="-1">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [`
    .app-body { display: flex; min-height: 100vh; position: relative; z-index: 2; }
    .license-banner {
      position: relative; z-index: 3; display: flex; gap: 12px; align-items: center; justify-content: center; flex-wrap: wrap;
      padding: 8px 16px; font-size: 13px; color: var(--text-primary); background: rgba(245, 158, 11, 0.16);
      border-block-end: 1px solid rgba(245, 158, 11, 0.5);
    }
    .license-banner.blocked { background: rgba(239, 68, 68, 0.16); border-block-end-color: rgba(239, 68, 68, 0.5); }
    .banner-link { color: var(--color-primary-light); font-weight: 600; }
  `]
})
export class ShellComponent {
  private desktop = inject(DesktopStatusService);
  readonly canManageLicense = inject(AuthService).can('system.manage');

  /** Desktop edition: the trial is ending soon, or over (changes are off until a license is activated). */
  readonly licenseNotice = computed(() => {
    const status = this.desktop.status();
    if (!status) return null;
    if (!canChangeData(status.licenseState)) return { blocked: true, endsAt: status.trialEndsAt };
    if (status.licenseState !== 'trial' || !status.trialEndsAt) return null;
    const daysLeft = (Date.parse(status.trialEndsAt) - Date.now()) / MS_PER_DAY;
    return daysLeft <= LICENSE_WARNING_DAYS ? { blocked: false, endsAt: status.trialEndsAt } : null;
  });

  constructor() {
    this.desktop.load().subscribe();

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
