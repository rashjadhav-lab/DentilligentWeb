import { formatPhone, greeting, joinParts } from './format';

describe('format helpers', () => {
  it('formats Indian mobile numbers', () => {
    expect(formatPhone(9800000001)).toBe('98000 00001');
    expect(formatPhone(919800000001)).toBe('+91 98000 00001');
  });

  it('shows unusual numbers as stored and hides empty ones', () => {
    expect(formatPhone(26040676)).toBe('26040676');
    expect(formatPhone(null)).toBe('');
    expect(formatPhone(0)).toBe('');
  });

  it('joins address parts without blanks', () => {
    expect(joinParts('1 Road', '', null, 'Pune', ' MH ')).toBe('1 Road, Pune, MH');
  });

  it('greets by time of day', () => {
    expect(greeting(new Date(2026, 0, 1, 9))).toBe('Good morning');
    expect(greeting(new Date(2026, 0, 1, 14))).toBe('Good afternoon');
    expect(greeting(new Date(2026, 0, 1, 20))).toBe('Good evening');
  });
});
