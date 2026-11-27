import { Component, DestroyRef, HostListener, OnInit, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { ArrowLeft, ArrowRight, Check, LucideAngularModule, X } from 'lucide-angular';
import QRCode from 'qrcode';
import { ApiError } from '../../core/api';
import { isoLokal, jamSekarang, rupiah, tanggalPanjang } from '../../core/format';
import { DataCabang } from '../../core/klinik';
import { Dokter, TiketJanji } from '../../core/model';
import { METODE_BAYAR, PENJAMIN } from '../../data/portal';
import { StatusPoli } from '../../shared/status-poli';

/** Isi awal saat form dibuka dari tombol tertentu, misalnya "Buat janji" di kartu dokter. */
export interface IsiAwalJanji {
  poli?: number | null;
  dokter?: number | null;
  tanggal?: string | null;
}

interface HariPilihan {
  iso: string;
  hari: string;
  tanggal: number;
  bulan: string;
  /** Diisi bila tanggal ini tidak bisa dipilih, misalnya "Jam lewat" atau "Tidak praktik". */
  alasan?: string;
}

// Form buat janji 5 langkah: layanan -> tanggal -> dokter dan jam -> data pasien -> pembayaran.
// Tanggal dipilih sebelum dokter, jadi yang ditampilkan hanya dokter yang benar-benar praktik pada tanggal itu.
const NAMA_HARI_SINGKAT = ['Min', 'Sen', 'Sel', 'Rab', 'Kam', 'Jum', 'Sab'];

@Component({
  selector: 'app-booking-modal',
  imports: [FormsModule, RouterLink, LucideAngularModule, StatusPoli],
  templateUrl: './booking-modal.html',
})
export class BookingModal implements OnInit {
  readonly isiAwal = input<IsiAwalJanji>({});
  /** Kode cabang tempat janji dibuat, ikut dikirim ke halaman Cek Antrean. */
  readonly kodeCabang = input('klinik-utama');
  /** Poli, dokter, dan booking cabang tempat janji dibuat. */
  readonly data = input.required<DataCabang>();
  readonly tutup = output<void>();

  private readonly sanitizer = inject(DomSanitizer);

  protected readonly ikon = { ArrowLeft, ArrowRight, Check, X };
  protected readonly namaLangkah = ['Layanan', 'Tanggal', 'Dokter & jam', 'Data pasien', 'Pembayaran'];
  protected readonly daftarMetode = METODE_BAYAR;
  protected readonly daftarPenjamin = PENJAMIN;
  protected readonly rupiah = rupiah;
  protected readonly tanggalPanjang = tanggalPanjang;
  protected readonly hariIni = isoLokal();
  private readonly jamKini = jamSekarang();

  protected readonly langkah = signal(0);
  protected readonly poliId = signal<number | null>(null);
  protected readonly dokterId = signal<number | null>(null);
  /** Dokter yang dipilih lewat tombol "Buat janji" di kartu dokter: tanggal hanya hari praktiknya. */
  private readonly dokterKunci = signal<number | null>(null);
  protected readonly tanggal = signal<string | null>(null);
  protected readonly jam = signal<string | null>(null);
  protected readonly metode = signal('Bayar di klinik');
  protected readonly galat = signal<Record<string, string>>({});
  protected readonly terisi = signal<string[]>([]);
  protected readonly mengirim = signal(false);
  protected readonly galatKirim = signal('');
  protected readonly tiket = signal<TiketJanji | null>(null);
  protected readonly qr = signal<SafeHtml | null>(null);

  protected form = { nama: '', nik: '', tglLahir: '', hp: '', penjamin: 'Umum', keluhan: '' };

  protected readonly poliAktif = computed(() => this.data().poli().filter((p) => p.aktif));
  protected readonly layanan = computed(() => this.data().poli().find((p) => p.id === this.poliId()));
  protected readonly dokter = computed(() => this.data().dokter().find((d) => d.id === this.dokterId()));
  protected readonly dokterPoli = computed(() => this.data().dokter().filter((d) => d.poliId === this.poliId()));

  /** Data dokter dari kartu dokter (bila form dibuka dari sana). */
  protected readonly dokterDariKartu = computed(() => this.dokterPoli().find((d) => d.id === this.dokterKunci()));

  /** Dokter yang dipertimbangkan saat menyusun tanggal: dokter dari kartu dokter, atau semua dokter poli. */
  private readonly dokterCalon = computed(() => {
    const kunci = this.dokterKunci();
    return kunci ? this.dokterPoli().filter((d) => d.id === kunci) : this.dokterPoli();
  });

  /** Dokter poli ini yang praktik pada tanggal terpilih (untuk hari ini: jamnya belum lewat semua). */
  protected readonly dokterPadaTanggal = computed(() => {
    const t = this.tanggal();
    return t ? this.dokterPoli().filter((d) => this.praktikPada(d, t)) : [];
  });

  /** Dokter praktik pada tanggal ISO itu; untuk hari ini juga harus masih ada jam yang belum lewat. */
  protected praktikPada(d: Dokter, iso: string): boolean {
    const hari = new Date(`${iso}T00:00:00`).getDay();
    return d.hari.includes(hari) && (iso !== this.hariIni || d.jam.some((j) => j > this.jamKini));
  }

  /** Hari praktik dalam teks singkat, misalnya "Sen, Rab, Jum". */
  protected hariPraktik(d: Dokter): string {
    return [1, 2, 3, 4, 5, 6, 0].filter((h) => d.hari.includes(h)).map((h) => NAMA_HARI_SINGKAT[h]).join(', ');
  }

  // Hari ini selalu tampil di depan (dengan alasan bila tidak bisa dipilih), lalu enam hari berikutnya
  // dalam 15 hari ke depan yang punya minimal satu dokter praktik di poli ini.
  protected readonly hariTersedia = computed<HariPilihan[]>(() => {
    const calon = this.dokterCalon();
    if (!calon.length) return [];
    const ke = (t: Date, alasan?: string): HariPilihan => ({
      iso: isoLokal(t),
      hari: t.toLocaleDateString('id-ID', { weekday: 'short' }),
      tanggal: t.getDate(),
      bulan: t.toLocaleDateString('id-ID', { month: 'short' }),
      alasan,
    });
    const sekarang = new Date();
    const praktikHariIni = calon.filter((d) => d.hari.includes(sekarang.getDay()));
    const alasanHariIni = praktikHariIni.length === 0 ? 'Tidak praktik'
      : praktikHariIni.some((d) => d.jam.some((j) => j > this.jamKini)) ? undefined : 'Jam lewat';
    const berikutnya = Array.from({ length: 14 }, (_, i) => {
      const t = new Date();
      t.setDate(t.getDate() + i + 1);
      return t;
    }).filter((t) => calon.some((d) => d.hari.includes(t.getDay()))).slice(0, 6);
    return [ke(sekarang, alasanHariIni), ...berikutnya.map((t) => ke(t))];
  });

  protected readonly bolehLanjut = computed(() =>
    [this.poliId() !== null, this.tanggal() !== null, !!(this.dokterId() && this.jam()), true, true][this.langkah()],
  );

  constructor() {
    // Kunci gulir halaman di belakang form selama form terbuka.
    document.body.style.overflow = 'hidden';
    inject(DestroyRef).onDestroy(() => (document.body.style.overflow = ''));

    // Jam yang sudah dipesan pasien lain diambil dari server setiap dokter atau tanggal berubah.
    effect((onCleanup) => {
      const dokterId = this.dokterId();
      const tanggal = this.tanggal();
      if (!dokterId || !tanggal) return;
      let aktif = true;
      onCleanup(() => (aktif = false));
      this.data().slotTerisi(dokterId, tanggal)
        .then((jam) => aktif && this.terisi.set(jam))
        .catch(() => aktif && this.terisi.set([]));
    });
  }

  ngOnInit() {
    const a = this.isiAwal();
    const dariKartu = a.dokter ? this.data().dokter().find((d) => d.id === a.dokter) : undefined;
    this.poliId.set(a.poli ?? dariKartu?.poliId ?? null);
    this.dokterKunci.set(dariKartu?.id ?? null);
    this.dokterId.set(dariKartu?.id ?? null);
    // Tanggal dari pencarian di hero dipakai bila ada dokter yang praktik pada tanggal itu.
    if (a.tanggal && this.hariTersedia().some((h) => h.iso === a.tanggal && !h.alasan)) this.tanggal.set(a.tanggal);
    this.langkah.set(this.poliId() === null ? 0 : this.tanggal() ? 2 : 1);
  }

  @HostListener('document:keydown.escape')
  protected tekanEscape() {
    this.tutup.emit();
  }

  protected jamPenuh(jam: string): boolean {
    return this.terisi().includes(jam) || (this.tanggal() === this.hariIni && jam <= this.jamKini);
  }

  protected pilihPoli(id: number) {
    if (id !== this.poliId()) this.dokterKunci.set(null);
    this.poliId.set(id);
    this.dokterId.set(null);
    this.tanggal.set(null);
    this.jam.set(null);
  }

  protected pilihDokter(d: Dokter) {
    this.dokterId.set(d.id);
    this.jam.set(null);
  }

  protected pilihTanggal(iso: string) {
    this.tanggal.set(iso);
    this.jam.set(null);
    // Dokter yang sudah dipilih tetap dipakai bila praktik pada tanggal baru; bila tidak, pilih ulang.
    const d = this.dokter();
    if (d && !this.praktikPada(d, iso)) this.dokterId.set(null);
  }

  protected kembali() {
    this.langkah.update((l) => l - 1);
  }

  protected async lanjut() {
    const l = this.langkah();
    if (l === 3 && !this.validasi()) return;
    if (l < 4) {
      this.langkah.set(l + 1);
      return;
    }
    this.mengirim.set(true);
    this.galatKirim.set('');
    try {
      const f = this.form;
      const hasil = await this.data().buatJanji({
        nama: f.nama.trim(), nik: f.nik, tanggalLahir: f.tglLahir, noHp: f.hp,
        poliId: this.poliId()!, dokterId: this.dokterId()!, penjamin: f.penjamin, keluhan: f.keluhan || null,
        tanggalJanji: this.tanggal()!, jamJanji: this.jam()!,
        metode: f.penjamin === 'BPJS Kesehatan' ? 'BPJS Kesehatan' : this.metode(),
      });
      this.tiket.set(hasil);
      this.buatQr(hasil);
    } catch (e) {
      const err = e instanceof ApiError ? e : new ApiError('Permintaan gagal diproses.', 0);
      this.galatKirim.set(err.message);
      // Jam baru saja diambil pasien lain: kembali ke langkah jadwal.
      if (err.status === 409 && err.message.startsWith('Jam')) {
        this.jam.set(null);
        this.langkah.set(2);
      }
    } finally {
      this.mengirim.set(false);
    }
  }

  protected tautanTiket(t: TiketJanji): string {
    return `${location.origin}/antrean?cabang=${this.kodeCabang()}&tiket=${t.tiket}&tanggal=${t.tanggal}`;
  }

  private validasi(): boolean {
    const f = this.form;
    const g: Record<string, string> = {};
    if (f.nama.trim().length < 3) g['nama'] = 'Isi nama lengkap, minimal 3 huruf.';
    if (!/^\d{16}$/.test(f.nik)) g['nik'] = 'NIK harus 16 digit angka.';
    if (!f.tglLahir) g['tglLahir'] = 'Pilih tanggal lahir.';
    if (!/^\d{10,13}$/.test(f.hp)) g['hp'] = 'Nomor HP harus 10 sampai 13 digit.';
    this.galat.set(g);
    return Object.keys(g).length === 0;
  }

  private async buatQr(t: TiketJanji) {
    // SVG dibuat sendiri oleh library dari teks tautan, jadi aman ditandai terpercaya.
    const svg = await QRCode.toString(this.tautanTiket(t), { type: 'svg', margin: 0, width: 128, color: { dark: '#0E4F4B', light: '#ffffff' } });
    this.qr.set(this.sanitizer.bypassSecurityTrustHtml(svg));
  }
}
