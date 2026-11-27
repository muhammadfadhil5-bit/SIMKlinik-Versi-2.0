// Tingkat tampilan 3D sesuai kemampuan perangkat, dipakai hero beranda dan hero halaman klinik.
// 3D penuh (laptop kuat), 3D ringan (kebanyakan HP), atau tanpa 3D ('2d': HP sangat lemah, hemat data,
// tanpa WebGL, atau pengaturan "kurangi gerakan"). Tanpa 3D, halaman cukup menampilkan gambar poster / denah 2D.
export type Tingkat = 'penuh' | 'ringan' | '2d';

export function tentukanTingkat(): Tingkat {
  const nav = navigator as Navigator & { deviceMemory?: number; connection?: { saveData?: boolean } };
  if (nav.connection?.saveData) return '2d';
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return '2d';
  const uji = document.createElement('canvas');
  if (!(uji.getContext('webgl2') ?? uji.getContext('webgl'))) return '2d';
  const memori = nav.deviceMemory ?? 4; // GB, hanya tersedia di Chrome/Edge
  const inti = navigator.hardwareConcurrency ?? 4;
  if (memori <= 2 || inti <= 2) return '2d';
  const hp = matchMedia('(pointer: coarse)').matches || innerWidth < 768;
  return hp || memori < 8 ? 'ringan' : 'penuh';
}
