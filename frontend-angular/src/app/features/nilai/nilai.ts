import { Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';

interface FormPenilaian { namaFasilitas: string; layanan: string; tanggal: string; status: 'AKTIF' | 'TERISI' | 'KEDALUWARSA'; kedaluwarsaPada: string }
type Aspek = 'nilaiPelayanan' | 'nilaiKebersihan' | 'nilaiWaktuTunggu' | 'nilaiDokter';

// Halaman penilaian kepuasan pasien (publik, tanpa login): dibuka dari link/QR di slip kasir, atau di tablet kasir.
// Satu link untuk satu kunjungan; setelah diisi atau lewat 7 hari tidak bisa dipakai lagi (dicek di server).
@Component({
  selector: 'app-nilai',
  imports: [FormsModule],
  template: `
    <main class="min-h-svh bg-base-200 grid place-items-center p-4">
      <section class="bg-base-100 border border-base-300 rounded-box p-6 w-full max-w-md">
        @if (memuat()) { <span class="loading loading-spinner text-primary"></span> }
        @else if (galat() && !form()) { <p class="text-error font-semibold">{{ galat() }}</p> }
        @else if (selesai()) {
          <p class="text-2xl font-extrabold">Terima kasih!</p>
          <p class="text-base-content/70 mt-2">Penilaian Anda membantu kami meningkatkan pelayanan.</p>
          @if (tablet()) { <p class="text-sm mt-4 text-base-content/60">Silakan kembalikan tablet ke petugas kasir.</p> }
        } @else if (form(); as f) {
          <p class="text-sm text-base-content/60">{{ f.namaFasilitas }}</p>
          <h1 class="text-2xl font-extrabold">Bagaimana kunjungan Anda?</h1>
          <p class="text-sm text-base-content/70 mt-1">{{ f.layanan }} · {{ f.tanggal }}</p>
          @if (f.status !== 'AKTIF') {
            <p class="alert alert-warning alert-soft mt-4 text-sm">{{ f.status === 'TERISI' ? 'Penilaian untuk kunjungan ini sudah diisi. Terima kasih!' : 'Link penilaian sudah kedaluwarsa (berlaku 7 hari).' }}</p>
          } @else {
            <div class="flex gap-1 mt-5" role="radiogroup" aria-label="Rating 1 sampai 5 bintang">
              @for (n of bintang; track n) {
                <button type="button" class="text-4xl leading-none cursor-pointer" [class.text-warning]="n <= rating" [class.text-base-content/25]="n > rating"
                  [attr.aria-label]="n + ' bintang'" [attr.aria-pressed]="rating === n" (click)="rating = n">★</button>
              }
            </div>
            <p class="text-sm mt-1 h-5">{{ label[rating] }}</p>
            <p class="text-sm font-semibold mt-4">Penilaian per aspek <span class="font-normal text-base-content/60">(opsional)</span></p>
            @for (a of aspek; track a.id) {
              <div class="flex items-center justify-between mt-1 text-sm">
                <span>{{ a.nama }}</span>
                <span>@for (n of bintang; track n) { <button type="button" class="text-xl cursor-pointer" [class.text-warning]="n <= (nilai[a.id] ?? 0)" [class.text-base-content/25]="n > (nilai[a.id] ?? 0)"
                  [attr.aria-label]="a.nama + ' ' + n + ' bintang'" (click)="nilai[a.id] = n">★</button> }</span>
              </div>
            }
            <textarea class="textarea w-full mt-4" rows="3" maxlength="1000" name="komentar" placeholder="Komentar atau saran (opsional)" [(ngModel)]="komentar"></textarea>
            @if (galat()) { <p role="alert" class="text-error text-sm mt-2">{{ galat() }}</p> }
            <button type="button" class="btn btn-primary btn-block mt-4" [disabled]="!rating || kirim()" (click)="simpan()">Kirim penilaian</button>
            <p class="text-xs text-base-content/50 mt-3">Nama Anda tidak ditampilkan di website. Komentar hanya dibaca tim layanan pelanggan kami.</p>
          }
        }
      </section>
    </main>
  `,
})
export class Nilai {
  readonly token = input.required<string>();
  private readonly rute = inject(ActivatedRoute);
  protected readonly bintang = [1, 2, 3, 4, 5];
  protected readonly label = ['', 'Sangat tidak puas', 'Tidak puas', 'Cukup', 'Puas', 'Sangat puas'];
  protected readonly aspek: { id: Aspek; nama: string }[] = [
    { id: 'nilaiPelayanan', nama: 'Pelayanan petugas' }, { id: 'nilaiKebersihan', nama: 'Kebersihan' },
    { id: 'nilaiWaktuTunggu', nama: 'Waktu tunggu' }, { id: 'nilaiDokter', nama: 'Dokter' },
  ];
  protected readonly form = signal<FormPenilaian | null>(null);
  protected readonly memuat = signal(true);
  protected readonly kirim = signal(false);
  protected readonly selesai = signal(false);
  protected readonly galat = signal('');
  protected rating = 0;
  protected nilai: Partial<Record<Aspek, number>> = {};
  protected komentar = '';
  /** Kode cabang (portal meneruskan ke server cabang itu) dan penanda diisi di tablet kasir. */
  private readonly cabang = this.rute.snapshot.queryParamMap.get('c') ?? '';
  protected readonly tablet = computed(() => this.rute.snapshot.queryParamMap.get('k') === 'tablet');

  constructor() { queueMicrotask(() => this.muat()); }

  private url() { return `/api/penilaian/isi/${encodeURIComponent(this.token())}${this.cabang ? `?fasilitas=${encodeURIComponent(this.cabang)}` : ''}`; }

  private async muat() {
    try {
      const r = await fetch(this.url());
      if (!r.ok) { this.galat.set(r.status === 404 ? 'Link penilaian tidak dikenal.' : 'Halaman penilaian belum bisa dimuat.'); return; }
      this.form.set(await r.json());
    } catch { this.galat.set('Halaman penilaian belum bisa dimuat. Periksa koneksi.'); }
    finally { this.memuat.set(false); }
  }

  protected async simpan() {
    this.kirim.set(true); this.galat.set('');
    try {
      const r = await fetch(this.url(), {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ rating: this.rating, ...this.nilai, komentar: this.komentar || null, kanal: this.tablet() ? 'TABLET' : 'LINK' }),
      });
      if (r.ok) this.selesai.set(true);
      else this.galat.set((await r.text()).replace(/^"|"$/g, '') || 'Penilaian gagal dikirim.');
    } catch { this.galat.set('Penilaian gagal dikirim. Periksa koneksi.'); }
    finally { this.kirim.set(false); }
  }
}
