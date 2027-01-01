import { Component, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { LanguageToggleComponent } from '../language-toggle/language-toggle.component';

/**
 * The frame of the sign-in screens: who the panel is for and the two steps of signing in (a real
 * sequence, so they are numbered) on one side, the step's form on the other.
 */
@Component({
  selector: 'admin-auth-frame',
  imports: [TranslocoDirective, LanguageToggleComponent],
  templateUrl: './auth-frame.component.html',
  styleUrl: './auth-frame.component.scss',
})
export class AuthFrameComponent {
  /** 1 = password, 2 = code from the app. */
  readonly step = input.required<1 | 2>();
}
