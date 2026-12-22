import { Pipe, PipeTransform } from '@angular/core';

/** Milisegundos restantes a cuenta regresiva `m:ss`. Solo da formato; un valor negativo se muestra como 0:00. */
@Pipe({ name: 'countdown' })
export class CountdownPipe implements PipeTransform {
  transform(remainingMs: number | null | undefined): string {
    const total = Math.ceil(Math.max(0, remainingMs ?? 0) / 1000);
    const m = Math.floor(total / 60);
    const s = total % 60;
    return `${m}:${s.toString().padStart(2, '0')}`;
  }
}
