import { ApplicationConfig, provideAppInitializer, provideBrowserGlobalErrorListeners, provideZoneChangeDetection, LOCALE_ID, inject } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { registerLocaleData } from '@angular/common';
import localeId from '@angular/common/locales/id';

import { routes } from './app.routes';
import { interceptorToken } from './core/api';
import { Outlet } from './core/outlet';
import { authInterceptor as interceptorErp } from './erp/core/interceptors/auth.interceptor';

registerLocaleData(localeId);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Modul ERP (folder erp/) memperbarui tampilan lewat zone.js, jadi deteksi perubahan berbasis zone diaktifkan.
    provideZoneChangeDetection({ eventCoalescing: true }),
    // Tautan /#cabang langsung menggulir ke bagian itu; pindah halaman kembali ke atas.
    // withComponentInputBinding: parameter alamat seperti :kode langsung jadi input komponen.
    provideRouter(
      routes,
      withInMemoryScrolling({ anchorScrolling: 'enabled', scrollPositionRestoration: 'enabled' }),
      withComponentInputBinding(),
    ),
    provideHttpClient(withFetch(), withInterceptors([interceptorToken, interceptorErp])),
    { provide: LOCALE_ID, useValue: 'id-ID' },
    // Cari tahu dulu server ini outlet apa (atau mode gabungan) sebelum halaman pertama tampil.
    provideAppInitializer(() => inject(Outlet).muat()),
  ],
};
