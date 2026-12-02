import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom, tap } from 'rxjs';

// Semua komunikasi dengan API lewat service ini.
// Alamat /api diteruskan ke backend ASP.NET oleh proxy.conf.json saat pengembangan.

export class ApiError extends Error {
  constructor(pesan: string, readonly status: number) {
    super(pesan);
  }
}

// ---- Token login: disimpan per tab, jadi tiap tab browser bisa login dengan peran berbeda ----

const KUNCI_TOKEN = 'simfaskes-token';

export const token = {
  ambil(): string | null {
    try { return sessionStorage.getItem(KUNCI_TOKEN); } catch { return null; }
  },
  simpan(nilai: string) {
    try { sessionStorage.setItem(KUNCI_TOKEN, nilai); } catch { /* browser menolak penyimpanan */ }
  },
  hapus() {
    try { sessionStorage.removeItem(KUNCI_TOKEN); } catch { /* browser menolak penyimpanan */ }
  },
};

/** Dipanggil saat server menjawab 401 (token kedaluwarsa). Diisi oleh service Auth. */
let saatSesiHabis: () => void = () => {};
export const aturSaatSesiHabis = (fungsi: () => void) => { saatSesiHabis = fungsi; };

/** Menempelkan token ke setiap request /api, dan mengeluarkan pengguna jika sesinya habis. */
export const interceptorToken: HttpInterceptorFn = (req, next) => {
  const t = token.ambil();
  const dikirim = t && req.url.startsWith('/api') ? req.clone({ setHeaders: { Authorization: `Bearer ${t}` } }) : req;
  const login = req.url.startsWith('/api/auth/login');
  return next(dikirim).pipe(
    tap({ error: (e) => { if (e instanceof HttpErrorResponse && e.status === 401 && !login) saatSesiHabis(); } }),
  );
};

const PESAN_UMUM: Record<number, string> = {
  401: 'Sesi berakhir. Silakan login kembali.',
  403: 'Peran Anda tidak boleh melakukan aksi ini.',
  404: 'Data tidak ditemukan.',
};

function pesanDari(err: HttpErrorResponse): string {
  if (err.status === 0) return 'Server API tidak bisa dihubungi. Pastikan backend sudah menyala.';
  // Proxy menjawab 5xx tanpa isi saat backend mati.
  if (err.status >= 500) return 'Server API sedang bermasalah. Pastikan backend sudah menyala.';
  const isi = err.error;
  if (typeof isi === 'string' && isi) return isi;
  if (isi?.errors) return Object.values(isi.errors as Record<string, string[]>).flat().join(' ');
  return isi?.detail ?? isi?.title ?? PESAN_UMUM[err.status] ?? 'Permintaan gagal diproses.';
}

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  get<T>(path: string): Promise<T> {
    return this.kirim(this.http.get<T>(`/api${path}`));
  }

  post<T>(path: string, body: unknown): Promise<T> {
    return this.kirim(this.http.post<T>(`/api${path}`, body));
  }

  put<T>(path: string, body: unknown): Promise<T> {
    return this.kirim(this.http.put<T>(`/api${path}`, body));
  }

  patch<T>(path: string, body: unknown): Promise<T> {
    return this.kirim(this.http.patch<T>(`/api${path}`, body));
  }

  delete<T>(path: string): Promise<T> {
    return this.kirim(this.http.delete<T>(`/api${path}`));
  }

  /** Unduh file yang butuh login (misalnya foto resep), lalu tampilkan lewat URL.createObjectURL. */
  blob(path: string): Promise<Blob> {
    return this.kirim(this.http.get(`/api${path}`, { responseType: 'blob' }));
  }

  private async kirim<T>(permintaan: Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(permintaan);
    } catch (e) {
      if (e instanceof HttpErrorResponse) throw new ApiError(pesanDari(e), e.status);
      throw new ApiError('Permintaan gagal diproses.', 0);
    }
  }
}
