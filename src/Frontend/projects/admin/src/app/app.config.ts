import { ApplicationConfig, inject, isDevMode, provideAppInitializer, provideZoneChangeDetection } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { provideTransloco } from '@jsverse/transloco';
import { TranslocoHttpLoader } from '@pms/core/i18n/transloco-loader';
import { routes } from './app.routes';
import { adminAuthInterceptor } from './core/admin-auth.interceptor';
import { ADMIN_LANGUAGES, AdminLanguageService } from './core/admin-language.service';
import { AdminTitleStrategy } from './core/admin-title.strategy';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes, withComponentInputBinding()),
    { provide: TitleStrategy, useExisting: AdminTitleStrategy },
    provideHttpClient(withFetch(), withInterceptors([adminAuthInterceptor])),
    provideTransloco({
      config: {
        availableLangs: [...ADMIN_LANGUAGES],
        defaultLang: 'en',
        fallbackLang: 'en',
        missingHandler: { useFallbackTranslation: true, logMissingKey: isDevMode() },
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      // The admin app's own files (projects/admin/public/i18n), served at /i18n/{lang}.json.
      loader: TranslocoHttpLoader,
    }),
    provideAppInitializer(() => inject(AdminLanguageService).init()),
  ],
};
