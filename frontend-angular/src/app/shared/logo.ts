import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

// Logo SIMKlinik: kotak gradasi tosca (warna Kemenkes) dengan tanda tambah putih, sama dengan favicon.svg.
@Component({
  selector: 'app-logo',
  imports: [RouterLink],
  template: `
    <a routerLink="/" class="inline-flex items-center gap-2.5 font-extrabold tracking-tight text-lg" aria-label="SIMKlinik, ke beranda">
      <svg viewBox="0 0 64 64" class="size-8 shrink-0" aria-hidden="true">
        <defs>
          <linearGradient id="logo-latar" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stop-color="#38B2AD" />
            <stop offset="1" stop-color="#03635F" />
          </linearGradient>
        </defs>
        <rect width="64" height="64" rx="16" fill="url(#logo-latar)" />
        <rect x="26" y="12" width="12" height="40" rx="4" fill="#FFFFFF" />
        <rect x="12" y="26" width="40" height="12" rx="4" fill="#FFFFFF" />
        <circle cx="32" cy="32" r="3.5" fill="#047D78" />
      </svg>
      <span [class]="terang() ? 'text-white' : 'text-primary'">SIM<span [class]="terang() ? 'text-white/80' : 'text-secondary'">Klinik</span></span>
    </a>
  `,
})
export class Logo {
  readonly terang = input(false);
}
