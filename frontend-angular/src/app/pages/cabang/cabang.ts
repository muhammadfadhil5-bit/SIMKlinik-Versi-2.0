import { Component, computed, effect, inject, input } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { cariCabang } from '../../data/cabang';
import { HalamanApotek } from '../apotek/apotek';
import { HalamanKlinik } from '../klinik/klinik';
import { InfoCabang } from './info-cabang';

// /cabang/:kode
// - Klinik yang sudah terhubung ke API  -> halaman klinik lengkap (poli, dokter, antrean, booking).
// - Apotek yang sudah terhubung          -> toko apotek (katalog, keranjang, pesan online).
// - Cabang lain                          -> halaman informasi cabang.
@Component({
  selector: 'app-cabang',
  imports: [HalamanApotek, HalamanKlinik, InfoCabang],
  template: `
    @if (cabang(); as c) {
      @if (c.jenis === 'klinik' && c.terhubung) {
        <app-halaman-klinik [cabang]="c" />
      } @else if (c.jenis === 'apotek' && c.terhubung) {
        <app-halaman-apotek [cabang]="c" />
      } @else {
        <app-info-cabang [cabang]="c" />
      }
    }
  `,
})
export class Cabang {
  /** Diisi otomatis dari alamat /cabang/:kode. */
  readonly kode = input<string>();
  protected readonly cabang = computed(() => cariCabang(this.kode() ?? null));

  constructor() {
    const router = inject(Router);
    const judul = inject(Title);
    effect(() => {
      const c = this.cabang();
      if (!c) router.navigateByUrl('/');
      else judul.setTitle(`${c.nama} · SIMKlinik`);
    });
  }
}
