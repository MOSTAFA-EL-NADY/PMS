import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AdminAuthService } from '../../core/admin-auth.service';
import { LanguageToggleComponent } from '../language-toggle/language-toggle.component';

/**
 * The panel's frame: a menu, who is signed in, and the screen. The purple rule along the top says
 * "platform admin" on every screen, so it is never mistaken for a shop's app in another tab.
 */
@Component({
  selector: 'admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslocoDirective, LanguageToggleComponent],
  templateUrl: './admin-shell.component.html',
  styleUrl: './admin-shell.component.scss',
})
export class AdminShellComponent {
  private auth = inject(AdminAuthService);
  private router = inject(Router);
  readonly admin = this.auth.admin;

  signOut(): void {
    this.auth.signOut();
    void this.router.navigate(['/sign-in']);
  }
}
