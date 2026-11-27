import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ArrowLeft, Check, LucideAngularModule, Search } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { tanggalPanjang } from '../../core/format';
import { StatusTiket } from '../../core/model';
import { CABANG } from '../../data/cabang';
import { ALUR_STATUS, STATUS } from '../../data/klinik-data';
import { Logo } from '../../shared/logo';
import { StatusBadge } from '../../shared/ui';

// Klinik yang punya antrean online (punya kode fasilitas di database).
const KLINIK = CABANG.filter((c) => c.jenis === 'klinik' && c.kodeFasilitas);

// /antrean?cabang=klinik-pratama&tiket=A-003&tanggal=2026-11-23
// Pasien mengecek posisi tiketnya. Nomor yang sama bisa ada di beberapa klinik,
// jadi klinik wajib dipilih (tanpa ?cabang= berarti Klinik Utama). Diperbarui setiap 5 detik.
@Component({
  selector: 'app-status-antrean',
  imports: [FormsModule, RouterLink, LucideAngularModule, Logo, StatusBadge],
  templateUrl: './status-antrean.html',
})
export class StatusAntrean {
  /** Diisi otomatis dari ?cabang=, ?tiket=, dan ?tanggal= di alamat. */
  readonly cabang = input<string>();
  readonly tiket = input<string>();
  readonly tanggal = input<string>();

  protected readonly daftarKlinik = KLINIK;
  /** Klinik yang sedang dicek; kode tidak dikenal atau kosong berarti klinik pertama (Klinik Utama). */
  protected readonly klinik = computed(() => KLINIK.find((c) => c.kode === this.cabang()) ?? KLINIK[0]);
  protected pilihKlinik = KLINIK[0].kode;

  private readonly api = inject(Api);
  private readonly router = inject(Router);

  protected readonly ikon = { ArrowLeft, Check, Search };
  protected readonly alur = ALUR_STATUS;
  protected readonly status = STATUS;
  protected readonly tanggalPanjang = tanggalPanjang;

  protected isian = '';
  protected readonly nomor = computed(() => (this.tiket() ?? '').toUpperCase());
  protected readonly data = signal<StatusTiket | null>(null);
  protected readonly galat = signal<ApiError | null>(null);
  protected readonly memuat = signal(false);

  protected readonly batal = computed(() => ['CANCELLED', 'NO_SHOW'].includes(this.data()?.status ?? ''));
  /** Urutan tahap saat ini; pemeriksaan lab dihitung sebagai tahap dokter. */
  protected readonly posisi = computed(() => {
    const k = this.data();
    if (!k) return -1;
    return ALUR_STATUS.indexOf(k.status === 'SUPPORTING_SERVICE' ? 'IN_CONSULTATION' : k.status);
  });

  constructor() {
    effect((onCleanup) => {
      const nomor = this.nomor();
      const tanggal = this.tanggal();
      const klinik = this.klinik();
      this.isian = nomor;
      this.pilihKlinik = klinik.kode;
      this.data.set(null);
      this.galat.set(null);
      if (!nomor) return;
      this.memuat.set(true);
      let aktif = true;
      const query = new URLSearchParams({ fasilitas: klinik.kodeFasilitas! });
      if (tanggal) query.set('tanggal', tanggal);
      const ambil = () =>
        this.api.get<StatusTiket>(`/antrean/tiket/${encodeURIComponent(nomor)}?${query}`)
          .then((d) => { if (aktif) { this.data.set(d); this.galat.set(null); } })
          .catch((e) => { if (aktif) { this.data.set(null); this.galat.set(e as ApiError); } })
          .finally(() => aktif && this.memuat.set(false));
      ambil();
      const t = setInterval(ambil, 5000);
      onCleanup(() => { aktif = false; clearInterval(t); });
    });
  }

  protected cari() {
    const nomor = this.isian.trim().toUpperCase();
    this.router.navigate(['/antrean'], { queryParams: nomor ? { cabang: this.pilihKlinik, tiket: nomor } : { cabang: this.pilihKlinik } });
  }

  protected catatanJam(s: string): string | undefined {
    return [...(this.data()?.riwayat ?? [])].reverse().find((r) => r.status === s)?.jam;
  }
}
