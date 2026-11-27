import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-tidak-ditemukan',
  imports: [RouterLink],
  template: `
    <main class="min-h-screen grid place-items-center p-6 text-center">
      <div>
        <p class="text-6xl font-extrabold text-primary">404</p>
        <p class="font-bold mt-3">Halaman tidak ditemukan</p>
        <a routerLink="/" class="btn btn-primary mt-5">Kembali ke beranda</a>
      </div>
    </main>
  `,
})
export class TidakDitemukan {}
