import { Component, input } from '@angular/core';
const paths: Record<string, string> = {
  box: 'M21 8l-9 5-9-5m9 5v9M3 8l9-5 9 5v10l-9 5-9-5zM7 5l9 5',
  dashboard: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  truck:
    'M1 4h13v13H1zM14 9h4l4 4v4h-8M5 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4M18 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4',
  clock: 'M12 8v5l3 2M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18',
  check: 'M5 12l4 4L19 6',
  search: 'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14M15 15l6 6',
  user: 'M12 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8M4 21v-2a8 8 0 0 1 16 0v2',
  logout: 'M9 4H4v16h5M9 12h12M17 8l4 4-4 4',
  arrow: 'M19 12H5m6-6-6 6 6 6',
  menu: 'M4 6h16M4 12h16M4 18h16',
  refresh: 'M20 7v5h-5M4 17v-5h5M6 6a8 8 0 0 1 14 6M18 18A8 8 0 0 1 4 12',
  shield: 'M12 3l8 3v6c0 5-8 9-8 9s-8-4-8-9V6zM8 12l3 3 5-6',
  pin: 'M12 21s7-7 7-12a7 7 0 0 0-14 0c0 5 7 12 7 12M12 6a3 3 0 1 0 0 6 3 3 0 0 0 0-6',
  eye: 'M2 12s4-7 10-7 10 7 10 7-4 7-10 7-10-7-10-7M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6',
  lock: 'M6 10h12v11H6zM8 10V7a4 4 0 0 1 8 0v3',
  alert: 'M12 3l10 18H2zM12 9v5m0 3v1',
  chart: 'M3 3v18h18M7 16l4-5 4 2 6-8',
};
@Component({
  selector: 'app-icon',
  template:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="path()"/></svg>',
  styles:
    ':host{display:inline-flex;width:1.3rem;height:1.3rem;flex-shrink:0}svg{width:100%;height:100%}',
})
export class Icon {
  name = input('box');
  path = () => paths[this.name()] ?? paths['box'];
}
