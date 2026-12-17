import { Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { initialsOf } from '../../utils/initials';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';
import { NavDrawerService } from '../shell/nav-drawer.service';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [LanguageSwitcherComponent, TranslocoDirective],
  templateUrl: './topbar.component.html',
  styleUrl: './topbar.component.scss'
})
export class TopbarComponent {
  private auth = inject(AuthService);
  private router = inject(Router);
  readonly drawer = inject(NavDrawerService);

  readonly user = this.auth.user;
  readonly userName = computed(() => this.user()?.username ?? '');
  readonly tenantName = computed(() => this.user()?.tenantName ?? '');
  readonly initials = computed(() => initialsOf(this.user()?.username));

  logout() {
    this.auth.logout();
    this.router.navigate(['/login']);
  }
}
