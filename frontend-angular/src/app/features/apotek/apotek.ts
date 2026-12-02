import {
  Component, DestroyRef, ElementRef, HostListener, afterNextRender, computed, effect, inject, input, signal, viewChild, NgZone } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ArrowDown, BadgeCheck, Bike, Check, Clock, FileText, LucideAngularModule, MapPin, Minus, Phone, Pill, Plus, Search,
  ShieldCheck, ShoppingBag, ShoppingCart, Store, Trash2, Truck, Upload, X,
} from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { rupiah } from '../../core/format';
import { CARA_BAYAR, KATEGORI, KATEGORI_TERKENDALI, ObatApotek, PesananDibuat, gambarObat } from '../../data/apotek';
import { Cabang } from '../../data/cabang';
import { Logo } from '../../shared/logo';
import { KeAtas, Muncul } from '../../shared/interaksi';
import { MenuHp, TautanMenu } from '../../shared/menu-hp';
import { tentukanTingkat } from '../../shared/tingkat-3d';
import type { PetaApotek } from './peta-apotek';

// Halaman toko apotek: katalog obat, keranjang, dan checkout.
// - Ambil sendiri: bayar di apotek saat mengambil obat.
// - Pesan ojol sendiri: pembeli memesan GoSend/GrabExpress untuk menjemput obat di apotek.
//   Ongkir dibayar pembeli di aplikasi ojol, dan obat wajib lunas lewat QRIS sebelum diserahkan ke kurir.
// - Obat keras: wajib unggah foto resep dokter, apoteker memeriksa sebelum pesanan diproses.

const BATAS_RESEP = 5 * 1024 * 1024;

@Component({
  selector: 'app-halaman-apotek',
  imports: [FormsModule, NgTemplateOutlet, RouterLink, LucideAngularModule, Logo, MenuHp, KeAtas, Muncul],
  templateUrl: './apotek.html',
})
export class HalamanApotek {
  /** Animasi 3D berjalan di luar zone Angular supaya setiap frame tidak memicu deteksi perubahan. */
  private readonly zona = inject(NgZone);
  readonly cabang = input.required<Cabang>();
  private readonly api = inject(Api);
  /** Dipakai untuk pesan singkat (toast) yang tampil di pojok layar. */
  private readonly pemberiTahu = inject(Klinik);

  protected readonly ikon = {
    ArrowDown, BadgeCheck, Bike, Check, Clock, FileText, MapPin, Minus, Phone, Pill, Plus, Search, ShieldCheck, ShoppingBag,
    ShoppingCart, Store, Trash2, Truck, Upload, X,
  };
  protected readonly gambarObat = gambarObat;
  protected readonly rupiah = rupiah;
  protected readonly kategoriInfo = KATEGORI;
  protected readonly caraBayar = Object.entries(CARA_BAYAR) as [string, string][];
  // Narkotika & psikotropika tidak dijual online, jadi tidak ada di saringan toko.
  protected readonly daftarKategori = [{ id: 'semua', label: 'Semua' },
    ...Object.entries(KATEGORI).filter(([id]) => !KATEGORI_TERKENDALI.includes(id)).map(([id, k]) => ({ id, label: k.label }))];

  protected readonly menu: TautanMenu[] = [
    { label: 'Semua cabang', link: '/', fragment: 'cabang' },
    { label: 'Katalog obat', link: null, fragment: 'katalog' },
    { label: 'Cara pesan', link: null, fragment: 'cara-pesan' },
    { label: 'Lacak pesanan', link: '/apotek/lacak' },
  ];
  protected readonly keunggulan = [
    { ikon: ShieldCheck, judul: 'Obat asli', ket: 'Langsung dari apotek klinik' },
    { ikon: BadgeCheck, judul: 'Dicek apoteker', ket: 'Termasuk resep dokter' },
    { ikon: Store, judul: 'Ambil sendiri', ket: 'Gratis, saat pesanan siap' },
    { ikon: Truck, judul: 'Bisa pakai ojol', ket: 'GoSend / GrabExpress' },
  ];

  protected readonly caraPesan = [
    ['Pilih obat', 'Masukkan obat ke keranjang. Obat keras ditandai “Wajib resep dokter”.'],
    ['Pilih cara terima', 'Ambil sendiri di apotek, atau pesan ojol sendiri untuk menjemput obat di apotek.'],
    ['Apoteker memeriksa', 'Pesanan dan resep diperiksa apoteker. Kami hubungi lewat WhatsApp bila perlu.'],
    ['Terima obat', 'Pantau status lewat Lacak Pesanan dengan kode pesanan dan nomor HP Anda.'],
  ];

  // ---- Katalog ----
  protected readonly katalog = signal<ObatApotek[]>([]);
  protected readonly status = signal<'memuat' | 'siap' | 'gagal'>('memuat');
  protected readonly cari = signal('');
  protected readonly kategori = signal('semua');

  protected readonly urutan = signal<'awal' | 'murah' | 'mahal' | 'nama'>('awal');
  protected readonly jumlahPerKategori = computed(() => {
    const n: Record<string, number> = { semua: this.katalog().length };
    for (const o of this.katalog()) n[o.kategori] = (n[o.kategori] ?? 0) + 1;
    return n;
  });

  protected readonly obatTampil = computed(() => {
    const kata = this.cari().trim().toLowerCase();
    const hasil = this.katalog().filter((o) =>
      (this.kategori() === 'semua' || o.kategori === this.kategori()) &&
      (!kata || o.nama.toLowerCase().includes(kata) || o.deskripsi?.toLowerCase().includes(kata)));
    const u = this.urutan();
    if (u === 'murah') hasil.sort((a, b) => a.harga - b.harga);
    else if (u === 'mahal') hasil.sort((a, b) => b.harga - a.harga);
    else if (u === 'nama') hasil.sort((a, b) => a.nama.localeCompare(b.nama, 'id'));
    return hasil;
  });

  // ---- Gambar produk & detail ----
  /** Id obat yang gambarnya gagal dimuat: ditampilkan dengan ikon pengganti. */
  protected readonly tanpaGambar = signal<ReadonlySet<number>>(new Set());
  protected readonly detail = signal<ObatApotek | null>(null);

  protected gambarGagal(o: ObatApotek) {
    this.tanpaGambar.update((s) => new Set(s).add(o.id));
  }

  // ---- Keranjang (disimpan di browser per apotek, jadi tidak hilang saat halaman dimuat ulang) ----
  protected readonly keranjang = signal<Record<number, number>>({});
  private readonly kunciKeranjang = computed(() => `simfaskes-keranjang-${this.cabang().kode}`);

  protected readonly isiKeranjang = computed(() =>
    this.katalog()
      .filter((o) => this.keranjang()[o.id])
      .map((o) => ({ obat: o, jumlah: Math.min(this.keranjang()[o.id], o.stok) }))
      .filter((i) => i.jumlah > 0),
  );
  protected readonly jumlahBarang = computed(() => this.isiKeranjang().reduce((n, i) => n + i.jumlah, 0));
  protected readonly subtotal = computed(() => this.isiKeranjang().reduce((n, i) => n + i.obat.harga * i.jumlah, 0));
  protected readonly perluResep = computed(() => this.isiKeranjang().some((i) => i.obat.perluResep));

  // ---- Checkout ----
  protected readonly checkout = signal(false);
  protected readonly nama = signal('');
  protected readonly hp = signal('');
  protected readonly metode = signal<'AMBIL' | 'ANTAR'>('AMBIL');
  protected readonly bayar = signal('TUNAI');
  protected readonly catatan = signal('');
  protected readonly resep = signal<File | null>(null);
  protected readonly galat = signal('');
  protected readonly mengirim = signal(false);
  protected readonly hasil = signal<PesananDibuat | null>(null);

  /** Total yang dibayar ke apotek. Ongkir ojol tidak termasuk karena dibayar pembeli di aplikasi ojol. */
  protected readonly total = computed(() => this.subtotal());

  // ---- Hero 3D: toko apotek yang hidup (lihat peta-apotek.ts) ----
  // Poster tampil seketika; scene 3D dimuat saat browser senggang lalu memudar masuk setelah model siap.
  // Perangkat lemah / hemat data / "kurangi gerakan" cukup melihat poster.
  protected readonly tingkat = tentukanTingkat();
  protected readonly siap3d = signal(false);
  private readonly kanvas = viewChild<ElementRef<HTMLCanvasElement>>('kanvas');
  private peta: PetaApotek | null = null;

  private pasang3d() {
    if (this.tingkat === '2d') return;
    let terlihat = true;
    const layarLebar = matchMedia('(min-width: 1024px)');
    const aturAktif = () => this.peta?.setAktif(terlihat && !document.hidden);
    const saatLebar = () => this.peta?.setGeserTeks(layarLebar.matches);
    layarLebar.addEventListener('change', saatLebar);
    const amati = new IntersectionObserver(([e]) => { terlihat = e.isIntersecting; aturAktif(); });
    document.addEventListener('visibilitychange', aturAktif);
    afterNextRender(() => {
      const kanvas = this.kanvas()?.nativeElement;
      if (!kanvas) return;
      amati.observe(kanvas);
      const muat = async () => {
        try {
          const { PetaApotek } = await import('./peta-apotek');
          this.peta = this.zona.runOutsideAngular(() => new PetaApotek(kanvas, this.tingkat as 'penuh' | 'ringan', () => this.siap3d.set(false)));
          saatLebar();
          aturAktif();
          await this.peta.siap;
          this.siap3d.set(true);
        } catch {
          this.siap3d.set(false);
        }
      };
      if ('requestIdleCallback' in window) requestIdleCallback(() => void muat(), { timeout: 1500 });
      else setTimeout(() => void muat(), 300);
    });
    inject(DestroyRef).onDestroy(() => {
      amati.disconnect();
      document.removeEventListener('visibilitychange', aturAktif);
      layarLebar.removeEventListener('change', saatLebar);
      this.peta?.hancurkan();
    });
  }

  constructor() {
    this.pasang3d();
    effect(() => {
      const kode = this.cabang().kodeFasilitas;
      if (kode) this.muat(kode);
      try { this.keranjang.set(JSON.parse(localStorage.getItem(this.kunciKeranjang()) ?? '{}')); } catch { this.keranjang.set({}); }
    });
    effect(() => {
      try { localStorage.setItem(this.kunciKeranjang(), JSON.stringify(this.keranjang())); } catch { /* penyimpanan ditolak */ }
    });
  }

  protected async muat(kode = this.cabang().kodeFasilitas!) {
    this.status.set('memuat');
    try {
      this.katalog.set(await this.api.get<ObatApotek[]>(`/apotek/katalog?fasilitas=${kode}`));
      this.status.set('siap');
    } catch {
      this.status.set('gagal');
    }
  }

  protected jumlah(id: number) {
    return this.keranjang()[id] ?? 0;
  }

  protected ubah(o: ObatApotek, selisih: number) {
    // Beri tahu sekali saat obat pertama kali masuk keranjang (pesan singkat di pojok layar).
    if (selisih > 0 && !this.jumlah(o.id) && o.stok) this.pemberiTahu.beriTahu(`${o.nama} masuk keranjang.`);
    this.keranjang.update((k) => {
      const baru = Math.max(0, Math.min(o.stok, 20, (k[o.id] ?? 0) + selisih));
      const { [o.id]: _, ...lain } = k;
      return baru ? { ...lain, [o.id]: baru } : lain;
    });
  }

  protected hapus(o: ObatApotek) {
    this.ubah(o, -this.jumlah(o.id));
  }

  protected pilihMetode(m: 'AMBIL' | 'ANTAR') {
    this.metode.set(m);
    if (m === 'ANTAR') this.bayar.set('QRIS'); // dijemput ojol wajib lunas lewat QRIS
  }

  protected bukaCheckout() {
    this.galat.set('');
    this.hasil.set(null);
    this.checkout.set(true);
  }

  @HostListener('document:keydown.escape')
  protected tutupCheckout() {
    if (this.detail()) return this.detail.set(null);
    if (this.mengirim()) return;
    this.checkout.set(false);
    if (this.hasil()) this.hasil.set(null);
  }

  protected pilihResep(e: Event) {
    const file = (e.target as HTMLInputElement).files?.[0] ?? null;
    this.galat.set('');
    if (file && file.size > BATAS_RESEP) {
      this.galat.set('Ukuran file resep maksimal 5 MB. Foto ulang dengan resolusi lebih kecil.');
      (e.target as HTMLInputElement).value = '';
      this.resep.set(null);
      return;
    }
    this.resep.set(file);
  }

  /** Pesan kesalahan isian di sisi browser. Server tetap memeriksa ulang semuanya. */
  private periksa(): string {
    if (this.nama().trim().length < 3) return 'Isi nama pemesan (minimal 3 huruf).';
    const hp = this.hp().replace(/\D/g, '');
    if (hp.length < 10 || hp.length > 14) return 'Isi nomor HP yang aktif, contoh 081234567890.';
    if (this.metode() === 'ANTAR' && this.bayar() !== 'QRIS') return 'Pesanan yang dijemput ojol wajib dibayar lewat QRIS.';
    if (this.perluResep() && !this.resep()) return 'Keranjang berisi obat keras. Unggah foto resep dokter.';
    return '';
  }

  protected async pesan() {
    const salah = this.periksa();
    this.galat.set(salah);
    if (salah) return;

    const data = {
      nama: this.nama().trim(),
      noHp: this.hp(),
      metode: this.metode(),
      metodeBayar: this.bayar(),
      catatan: this.catatan().trim() || null,
      item: this.isiKeranjang().map((i) => ({ obatId: i.obat.id, jumlah: i.jumlah })),
    };
    const form = new FormData();
    form.append('data', JSON.stringify(data));
    const resep = this.resep();
    if (this.perluResep() && resep) form.append('resep', resep);

    this.mengirim.set(true);
    try {
      const hasil = await this.api.post<PesananDibuat>(`/apotek/pesan?fasilitas=${this.cabang().kodeFasilitas}`, form);
      this.hasil.set(hasil);
      this.keranjang.set({});
      this.resep.set(null);
      this.catatan.set('');
      this.muat(); // stok di katalog ikut berkurang
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Pesanan gagal dikirim. Coba lagi.');
      if (e instanceof ApiError && e.status === 409) this.muat();
    } finally {
      this.mengirim.set(false);
    }
  }
}
