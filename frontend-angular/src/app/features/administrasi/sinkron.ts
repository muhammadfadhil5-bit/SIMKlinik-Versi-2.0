import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CloudDownload, CloudOff, Cloud, LucideAngularModule, RadioTower, RefreshCw, Send, Wifi, WifiOff } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Outlet } from '../../core/outlet';
import { PageHeader } from '../../shared/ui';

interface Kiriman { jenis: string; ringkasan: string; nilaiJuta: number; dibuatPada: string; terkirimPada: string | null }
interface StatusSinkron {
  modeOutlet: boolean; simulasiOffline: boolean; terhubungCloud: boolean; tertunda: number; terkirimTotal: number;
  terakhirBerhasil: string | null; terakhirCoba: string | null; galat: string | null; log: string[]; antrean: Kiriman[];
  masterVersion: number; masterTerakhirTarik: string | null; akunDariCloud: number;
  realtimeTersambung: boolean; realtimeSejak: string | null; realtimePesanTerakhir: string | null; realtimeGalat: string | null;
  realtimeSambungUlang: number; tarikGalat: string | null; pakaiToken: boolean; transferMenunggu: number; promoAktif: number;
}
interface LogSinkron { id: number; waktu: string; arah: string; tingkat: string; pesan: string; detail: string | null }

// Panel sinkronisasi server lokal ke cloud ERP (menu Dashboard Outlet > Status Koneksi dan Sinkronisasi).
// Tombol "Putus internet" mensimulasikan internet cabang mati: pelayanan tetap jalan, transaksi menunggu,
// dan cloud menampilkan outlet ini offline. Saat disambung lagi, semua transaksi tertunda terkirim.
@Component({
  selector: 'app-sinkron',
  imports: [PageHeader, LucideAngularModule, RouterLink],
  template: `
    <app-page-header judul="Sinkronisasi Cloud" [sub]="'Server lokal ' + (outlet.info().nama ?? '') + ' ke server pusat (VPS)'">
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    @if (s(); as s) {
      @if (!s.modeOutlet) {
        <p class="alert alert-info alert-soft text-sm">Server ini berjalan dalam mode gabungan (semua cabang di satu server), jadi tidak ada sinkronisasi ke cloud.</p>
      } @else {
        <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <p class="text-sm text-base-content/70">Internet cabang</p>
            @if (s.simulasiOffline) {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#b3261e]"><lucide-icon [img]="ikon.WifiOff" class="size-5" aria-hidden="true" /> Terputus</p>
              <p class="text-xs text-base-content/65 mt-1">Simulasi demo</p>
            } @else {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#006300]"><lucide-icon [img]="ikon.Wifi" class="size-5" aria-hidden="true" /> Tersambung</p>
            }
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <p class="text-sm text-base-content/70">Server pusat (VPS)</p>
            @if (s.terhubungCloud) {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#006300]"><lucide-icon [img]="ikon.Cloud" class="size-5" aria-hidden="true" /> Terhubung</p>
            } @else {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#b3261e]"><lucide-icon [img]="ikon.CloudOff" class="size-5" aria-hidden="true" /> Tidak terhubung</p>
            }
            <p class="text-xs text-base-content/65 mt-1">Terakhir berhasil: {{ jam(s.terakhirBerhasil) }}</p>
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <p class="text-sm text-base-content/70">Menunggu dikirim</p>
            <p class="text-3xl font-extrabold tabular-nums mt-1" [class]="s.tertunda > 0 ? 'text-[#b3261e]' : ''">{{ s.tertunda }}</p>
            <p class="text-xs text-base-content/65 mt-1">transaksi tersimpan di server lokal</p>
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <p class="text-sm text-base-content/70">Realtime (WebSocket)</p>
            @if (s.realtimeTersambung) {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#006300]"><lucide-icon [img]="ikon.RadioTower" class="size-5" aria-hidden="true" /> Online</p>
              <p class="text-xs text-base-content/65 mt-1">Sejak {{ jam(s.realtimeSejak) }} · pesan terakhir {{ jam(s.realtimePesanTerakhir) }}</p>
            } @else {
              <p class="text-xl font-extrabold mt-1 flex items-center gap-2 text-[#b3261e]"><lucide-icon [img]="ikon.RadioTower" class="size-5" aria-hidden="true" /> Offline</p>
              <p class="text-xs text-base-content/65 mt-1">Polling berkala tetap jalan{{ s.realtimeSambungUlang ? ' · mencoba sambung ulang (' + s.realtimeSambungUlang + 'x)' : '' }}</p>
            }
          </section>
        </div>
        @if (!s.pakaiToken) {
          <p class="alert alert-warning alert-soft text-sm mt-3">Server cabang ini belum memakai token sinkron. Minta token ke Super Admin pusat (menu Outlet → Token sinkron), lalu isi <code>Outlet__SyncToken</code> di pengaturan server cabang.</p>
        }
        @if (s.realtimeGalat && !s.realtimeTersambung) { <p class="text-xs text-base-content/70 mt-2">Realtime: {{ s.realtimeGalat }}</p> }
        @if (s.galat && !s.terhubungCloud) { <p class="text-xs text-base-content/70 mt-1">Kirim: {{ s.galat }}</p> }
        @if (s.tarikGalat) { <p class="text-xs text-base-content/70 mt-1">Tarik: {{ s.tarikGalat }}</p> }

        <section class="bg-base-100 border border-base-300 rounded-box p-4 mt-4 flex flex-wrap items-center gap-3">
          <div class="flex-1 min-w-60">
            <h2 class="font-extrabold">Simulasi internet mati</h2>
            <p class="text-sm text-base-content/70">Untuk demo: putuskan kiriman ke cloud. Pendaftaran, kasir, farmasi tetap berjalan normal di server lokal.</p>
          </div>
          @if (s.simulasiOffline) {
            <button type="button" class="btn btn-success" [disabled]="proses()" (click)="simulasi(false)">
              <lucide-icon [img]="ikon.Wifi" class="size-4" aria-hidden="true" /> Sambungkan lagi
            </button>
          } @else {
            <button type="button" class="btn btn-error btn-outline" [disabled]="proses()" (click)="simulasi(true)">
              <lucide-icon [img]="ikon.WifiOff" class="size-4" aria-hidden="true" /> Putus internet
            </button>
          }
          <button type="button" class="btn btn-ghost" [disabled]="proses() || s.simulasiOffline" (click)="kirim()">
            <lucide-icon [img]="ikon.Send" class="size-4" aria-hidden="true" /> Sinkron manual
          </button>
        </section>
        <!-- Arah sebaliknya: cloud -> lokal (server lokal rutin bertanya ke /api/sync/pull) -->
        <section class="bg-base-100 border border-base-300 rounded-box p-4 mt-4 flex flex-wrap items-center gap-3">
          <div class="flex-1 min-w-60">
            <h2 class="font-extrabold">Data dari pusat</h2>
            <p class="text-sm text-base-content/70">
              Akun HR (termasuk reset password), tarif, master obat, master dokter, promo, dan transfer stok ditarik otomatis:
              langsung saat pusat memberi tahu lewat WebSocket, dan polling berkala sebagai cadangan. Yang ditarik hanya perubahan sejak versi terakhir.
              Versi data pusat: <b>{{ s.masterVersion < 0 ? 'belum diambil' : 'v' + s.masterVersion }}</b> ·
              akun dari pusat: <b>{{ s.akunDariCloud }}</b> · promo aktif: <b>{{ s.promoAktif }}</b> · sinkron terakhir: {{ jam(s.masterTerakhirTarik) }}
              @if (s.transferMenunggu) { · <a routerLink="/staff/transfer-stok" class="link link-primary font-bold">{{ s.transferMenunggu }} transfer stok menunggu konfirmasi</a> }
            </p>
          </div>
          <button type="button" class="btn btn-ghost" [disabled]="proses() || s.simulasiOffline" (click)="tarik()">
            <lucide-icon [img]="ikon.CloudDownload" class="size-4" aria-hidden="true" /> Tarik data pusat
          </button>
        </section>
        @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mt-3">{{ galat() }}</p> }

        <div class="grid gap-4 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)] mt-4">
          <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
            <h2 class="font-extrabold px-4 pt-4 pb-2">Antrean kiriman terbaru</h2>
            <div class="overflow-x-auto">
              <table class="table table-sm">
                <thead><tr><th>Waktu</th><th>Jenis</th><th>Keterangan</th><th class="text-right">Nilai</th><th>Status</th></tr></thead>
                <tbody>
                  @for (k of s.antrean; track $index) {
                    <tr>
                      <td class="tabular-nums whitespace-nowrap">{{ jam(k.dibuatPada) }}</td>
                      <td class="whitespace-nowrap">{{ k.jenis }}</td>
                      <td>{{ k.ringkasan }}</td>
                      <td class="text-right tabular-nums whitespace-nowrap">{{ k.nilaiJuta ? rupiah(k.nilaiJuta * 1000000) : '-' }}</td>
                      <td>
                        @if (k.terkirimPada) { <span class="badge badge-sm badge-success badge-soft">Terkirim</span> }
                        @else { <span class="badge badge-sm badge-warning badge-soft">Menunggu</span> }
                      </td>
                    </tr>
                  } @empty {
                    <tr><td colspan="5" class="text-center text-base-content/60 py-6">Belum ada transaksi.</td></tr>
                  }
                </tbody>
              </table>
            </div>
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <h2 class="font-extrabold">Log sinkronisasi</h2>
            <ul class="mt-2 space-y-1 text-sm font-mono">
              @for (l of s.log; track $index) { <li>{{ l }}</li> } @empty { <li class="text-base-content/60 font-sans">Belum ada catatan.</li> }
            </ul>
          </section>
        </div>

        <!-- Log tersimpan di database lokal: tetap ada walau server restart, untuk menelusuri error sinkron. -->
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden mt-4">
          <div class="flex flex-wrap items-center gap-2 px-4 pt-4 pb-2">
            <h2 class="font-extrabold flex-1">Riwayat sinkron & error</h2>
            <select class="select select-sm w-40" aria-label="Filter tingkat" (change)="filterLog($any($event.target).value)">
              <option value="">Semua</option><option value="ERROR">Error</option><option value="PERINGATAN">Peringatan</option><option value="INFO">Info</option>
            </select>
          </div>
          <div class="overflow-x-auto max-h-96">
            <table class="table table-sm">
              <thead><tr><th>Waktu</th><th>Arah</th><th>Tingkat</th><th>Pesan</th></tr></thead>
              <tbody>
                @for (l of logDb(); track l.id) {
                  <tr>
                    <td class="tabular-nums whitespace-nowrap text-xs">{{ waktu(l.waktu) }}</td>
                    <td class="text-xs">{{ l.arah }}</td>
                    <td><span class="badge badge-sm" [class]="l.tingkat === 'ERROR' ? 'badge-error badge-soft' : l.tingkat === 'PERINGATAN' ? 'badge-warning badge-soft' : 'badge-ghost'">{{ l.tingkat }}</span></td>
                    <td class="text-sm">{{ l.pesan }}@if (l.detail) { <details class="text-xs"><summary class="cursor-pointer text-base-content/60">detail</summary><pre class="whitespace-pre-wrap">{{ l.detail }}</pre></details> }</td>
                  </tr>
                } @empty { <tr><td colspan="4" class="text-center text-base-content/60 py-5">Belum ada catatan.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
    } @else {
      <span class="loading loading-spinner text-primary"></span>
    }
  `,
})
export class Sinkron {
  private readonly api = inject(Api);
  protected readonly outlet = inject(Outlet);
  protected readonly ikon = { Cloud, CloudDownload, CloudOff, RadioTower, RefreshCw, Send, Wifi, WifiOff };
  protected readonly logDb = signal<LogSinkron[]>([]);
  private tingkat = '';
  private putaran = 0;
  protected readonly rupiah = rupiah;
  protected readonly s = signal<StatusSinkron | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly tertunda = computed(() => this.s()?.tertunda ?? 0);

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 3000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  protected async muat() {
    try { this.s.set(await this.api.get<StatusSinkron>('/sinkron/status')); } catch { /* dicoba lagi */ }
    // Log database cukup dimuat tiap 4 putaran (±12 detik).
    if (this.putaran++ % 4 === 0) this.muatLog();
  }

  protected async simulasi(offline: boolean) { await this.jalankan(() => this.api.post('/sinkron/simulasi', { offline })); }
  protected async kirim() { await this.jalankan(() => this.api.post('/sinkron/kirim', {})); }
  protected async tarik() { await this.jalankan(() => this.api.post('/sinkron/tarik', {})); }

  private async jalankan(aksi: () => Promise<unknown>) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected filterLog(t: string) { this.tingkat = t; this.muatLog(); }
  private async muatLog() {
    try { this.logDb.set(await this.api.get<LogSinkron[]>(`/sinkron/log${this.tingkat ? '?tingkat=' + this.tingkat : ''}`)); } catch { /* dicoba lagi */ }
  }
  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit', second: '2-digit' }); }

  protected jam(iso: string | null) {
    return iso ? new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit', second: '2-digit' }) : '-';
  }
}
