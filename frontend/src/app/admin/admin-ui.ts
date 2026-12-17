import { Component, Injectable, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';

/** Small toast notifications for the Wire Room. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  readonly current = signal<{ text: string; kind: 'ok' | 'err' } | null>(null);
  private timer: ReturnType<typeof setTimeout> | null = null;
  ok(text: string) { this.show(text, 'ok'); }
  error(text: string) { this.show(text, 'err'); }
  private show(text: string, kind: 'ok' | 'err') {
    this.current.set({ text, kind });
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => this.current.set(null), kind === 'err' ? 6000 : 3000);
  }
}

/** ISO (UTC) → value for <input type="datetime-local"> in the browser's local time. */
export function toLocalInput(iso: string | null | undefined): string {
  if (!iso) return '';
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** <input type="datetime-local"> value → ISO (UTC). */
export function fromLocalInput(value: string | null | undefined): string | null {
  if (!value) return null;
  const d = new Date(value);
  return isNaN(d.getTime()) ? null : d.toISOString();
}

export interface ChartPoint { label: string; value: number; }

/**
 * Single-series column chart (one measure per chart — never a dual axis).
 * Thin bars with 4px rounded tops anchored to the baseline, recessive grid,
 * a hover tooltip on every bar (with a hit target taller than the bar), and a table view.
 */
@Component({
  selector: 'wr-bar-chart',
  imports: [DecimalPipe],
  template: `
    <div class="flex items-baseline justify-between gap-2">
      <h3 class="text-sm font-bold text-stone-800">{{ title() }}</h3>
      <button type="button" class="wr-btn-link text-xs" (click)="showTable.set(!showTable())" [attr.aria-pressed]="showTable()">
        {{ showTable() ? 'Show chart' : 'Show table' }}
      </button>
    </div>
    <p class="mb-2 text-xs text-stone-500">Total {{ total() | number }}</p>
    @if (showTable()) {
      <div class="max-h-56 overflow-auto">
        <table class="wr-table">
          <thead><tr><th>Date</th><th class="text-right">{{ title() }}</th></tr></thead>
          <tbody>@for (p of points(); track p.label) { <tr><td>{{ p.label }}</td><td class="text-right tabular-nums">{{ p.value | number }}</td></tr> }</tbody>
        </table>
      </div>
    } @else {
      <div class="relative">
        <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" class="block w-full" role="img" [attr.aria-label]="title() + ', ' + points().length + ' days, total ' + total()">
          @for (g of grid(); track g.y) {
            <line [attr.x1]="padL" [attr.x2]="W" [attr.y1]="g.y" [attr.y2]="g.y" stroke="#e7e5e4" stroke-width="1" />
            <text [attr.x]="padL - 6" [attr.y]="g.y + 3" text-anchor="end" font-size="10" fill="#78716c">{{ g.label }}</text>
          }
          <line [attr.x1]="padL" [attr.x2]="W" [attr.y1]="H - padB" [attr.y2]="H - padB" stroke="#a8a29e" stroke-width="1" />
          @for (b of bars(); track b.label; let i = $index) {
            <g (mouseenter)="hover.set(i)" (mouseleave)="hover.set(null)" (focus)="hover.set(i)" (blur)="hover.set(null)" tabindex="0"
               [attr.aria-label]="b.label + ': ' + b.value">
              <rect [attr.x]="b.x - b.gap / 2" [attr.y]="padT" [attr.width]="b.w + b.gap" [attr.height]="H - padT - padB" fill="transparent" />
              <path [attr.d]="b.path" [attr.fill]="hover() === i ? '#812D25' : color()" />
            </g>
            @if (b.showLabel) {
              <text [attr.x]="b.x + b.w / 2" [attr.y]="H - padB + 14" text-anchor="middle" font-size="10" fill="#78716c">{{ b.short }}</text>
            }
          }
        </svg>
        @if (hover() !== null && bars()[hover()!]; as b) {
          <div class="pointer-events-none absolute -translate-x-1/2 rounded bg-ink px-2 py-1 text-xs text-paper shadow"
               [style.left.%]="(b.x + b.w / 2) / W * 100" [style.top.%]="Math.max(0, (b.top - 34) / H * 100)">
            <div class="font-bold">{{ b.value | number }}</div><div class="opacity-80">{{ b.label }}</div>
          </div>
        }
      </div>
    }
  `
})
export class BarChart {
  readonly title = input('');
  readonly points = input<ChartPoint[]>([]);
  readonly color = input('#1C1B18');
  readonly showTable = signal(false);
  readonly hover = signal<number | null>(null);
  readonly Math = Math;
  readonly W = 560; readonly H = 180; readonly padL = 34; readonly padB = 22; readonly padT = 8;

  readonly total = computed(() => this.points().reduce((s, p) => s + p.value, 0));
  private readonly max = computed(() => {
    const m = Math.max(0, ...this.points().map(p => p.value));
    if (m <= 4) return 4;
    const mag = Math.pow(10, Math.floor(Math.log10(m)));
    return Math.ceil(m / mag) * mag;
  });
  readonly grid = computed(() => [0, .5, 1].map(f => ({
    y: this.H - this.padB - f * (this.H - this.padB - this.padT),
    label: Math.round(this.max() * f).toLocaleString()
  })));
  readonly bars = computed(() => {
    const pts = this.points();
    const n = Math.max(1, pts.length);
    const slot = (this.W - this.padL) / n;
    const w = Math.max(3, Math.min(28, slot * 0.62));
    const every = Math.ceil(n / 8);
    const plotH = this.H - this.padB - this.padT;
    return pts.map((p, i) => {
      const h = p.value <= 0 ? 0 : Math.max(2, (p.value / this.max()) * plotH);
      const x = this.padL + i * slot + (slot - w) / 2;
      const base = this.H - this.padB;
      const top = base - h;
      const r = Math.min(4, w / 2, h);
      const path = h === 0 ? '' :
        `M${x},${base} V${top + r} Q${x},${top} ${x + r},${top} H${x + w - r} Q${x + w},${top} ${x + w},${top + r} V${base} Z`;
      return { label: p.label, short: p.label.slice(5), value: p.value, x, w, gap: slot - w, top, path, showLabel: i % every === 0 || i === n - 1 };
    });
  });
}
