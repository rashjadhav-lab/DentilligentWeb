import { Pipe, PipeTransform } from '@angular/core';

/** 9800000001 → "98000 00001"; 919800000001 → "+91 98000 00001". Anything else is shown as stored. */
export function formatPhone(value: number | string | null | undefined): string {
  if (value === null || value === undefined || value === '' || value === 0) return '';
  const digits = String(value).replace(/\D/g, '');
  if (digits.length === 10) return `${digits.slice(0, 5)} ${digits.slice(5)}`;
  if (digits.length === 12 && digits.startsWith('91')) return `+91 ${digits.slice(2, 7)} ${digits.slice(7)}`;
  return String(value);
}

/** Joins address parts, skipping empty ones. */
export function joinParts(...parts: (string | null | undefined)[]): string {
  return parts.map((p) => (p ?? '').trim()).filter(Boolean).join(', ');
}

/** "Good morning" / "Good afternoon" / "Good evening" by the viewer's local time. */
export function greeting(date = new Date()): string {
  const h = date.getHours();
  return h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening';
}

@Pipe({ name: 'phone' })
export class PhonePipe implements PipeTransform {
  transform(value: number | string | null | undefined): string {
    return formatPhone(value);
  }
}
