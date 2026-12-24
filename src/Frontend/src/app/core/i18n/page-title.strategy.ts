import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';

const APP_NAME = 'PMS';

/**
 * The browser tab's title: the screen's name in the user's language, then the app's name. A route's
 * `title` is a translation key; switching the language renames the open tab.
 */
@Injectable({ providedIn: 'root' })
export class PageTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly transloco = inject(TranslocoService);
  private key: string | undefined;

  constructor() {
    super();
    this.transloco.langChanges$.subscribe(() => this.apply());
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.key = this.buildTitle(snapshot);
    this.apply();
  }

  private apply(): void {
    // Before the first screen is known, index.html's own title stays.
    if (this.key) this.title.setTitle(`${this.transloco.translate(this.key)} · ${APP_NAME}`);
  }
}
