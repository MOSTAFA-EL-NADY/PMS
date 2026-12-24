import { ApplicationConfig, ErrorHandler, inject, isDevMode, provideAppInitializer, provideEnvironmentInitializer, provideZoneChangeDetection } from '@angular/core';
import { TitleStrategy, provideRouter } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideTransloco } from '@jsverse/transloco';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { connectivityInterceptor } from './core/offline/connectivity.service';
import { LanguageService, SUPPORTED_LANGUAGES } from './core/i18n/language.service';
import { PageTitleStrategy } from './core/i18n/page-title.strategy';
import { TranslocoHttpLoader } from './core/i18n/transloco-loader';
import { GlobalErrorHandler } from './core/logging/global-error-handler';
import { ClientLogService } from './core/logging/client-log.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    // Uncaught errors: console as before, plus the server log (signed-in users only).
    { provide: ErrorHandler, useClass: GlobalErrorHandler },
    provideEnvironmentInitializer(() => inject(ClientLogService).listenToWindow()),
    provideRouter(routes),
    { provide: TitleStrategy, useExisting: PageTitleStrategy },
    provideHttpClient(withFetch(), withInterceptors([connectivityInterceptor, authInterceptor])),
    provideTransloco({
      config: {
        availableLangs: [...SUPPORTED_LANGUAGES],
        defaultLang: 'en',
        fallbackLang: 'en',
        missingHandler: { useFallbackTranslation: true, logMissingKey: isDevMode() },
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      loader: TranslocoHttpLoader,
    }),
    // Load the user's language (and set <html dir>) before the first render — no flash of keys.
    provideAppInitializer(() => inject(LanguageService).init()),
  ]
};
