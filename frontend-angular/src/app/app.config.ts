import { ApplicationConfig, provideBrowserGlobalErrorListeners, LOCALE_ID } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { registerLocaleData } from '@angular/common';
import localeId from '@angular/common/locales/id';

import { routes } from './app.routes';
import { interceptorToken } from './core/api';

registerLocaleData(localeId);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Tautan /#cabang langsung menggulir ke bagian itu; pindah halaman kembali ke atas.
    // withComponentInputBinding: parameter alamat seperti :kode langsung jadi input komponen.
    provideRouter(
      routes,
      withInMemoryScrolling({ anchorScrolling: 'enabled', scrollPositionRestoration: 'enabled' }),
      withComponentInputBinding(),
    ),
    provideHttpClient(withFetch(), withInterceptors([interceptorToken])),
    { provide: LOCALE_ID, useValue: 'id-ID' },
  ],
};
