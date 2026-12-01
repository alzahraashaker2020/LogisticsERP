import { QrScanner } from './qr-scanner';
import {
  Component,
  DestroyRef,
  inject,
  input,
  output,
  signal,
  effect,
  HostListener,
  ElementRef,
} from '@angular/core';
import { Operations } from '../core/operations';
import { map } from 'rxjs';
import { firstValueFrom } from 'rxjs';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Page, Shipment, statusLabel } from '../core/models';
import { cashError } from '../core/cash';
export function trackingNumbers(text: string) {
  return [
    ...new Set(
      text
        .split(/[\s,;،]+/)
        .map((t) => t.trim())
        .filter(Boolean)
        .map((t) => t.toUpperCase()),
    ),
  ];
}
@Component({
  selector: 'app-shipment-picker',
  imports: [QrScanner, FormsModule],
  template: `
<app-qr-scanner [disabled]="disabled()" (scanned)="add.emit([$event])"/>    <section class="panel detail-card shipment-panel">
      <h2>{{ heading() }}</h2>
      @if (assignmentFilters()) {
        <div class="operation-form-grid">
          @if (branchFilter()) {
            <div>
              <label for="shipmentBranchFilter">فرع الشحنات</label
              ><select
                id="shipmentBranchFilter"
                [(ngModel)]="branchId"
                (ngModelChange)="filtersChanged()"
                [disabled]="disabled() || loading()"
              >
                <option [ngValue]="0">كل الفروع</option>
                @for (b of branches(); track b.branchId) {
                  <option [ngValue]="b.branchId">{{ b.name }}</option>
                }
              </select>
            </div>
          }
          <div>
            <label for="assignGov">محافظة الشحنات</label
            ><select
              id="assignGov"
              [(ngModel)]="governorateId"
              (ngModelChange)="governorateChanged()"
              [disabled]="disabled() || loading()"
            >
              <option [ngValue]="0">كل المحافظات</option>
              @for (g of governors(); track g.id) {
                <option [ngValue]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>
          <div>
            <label for="assignArea">منطقة الشحنات</label
            ><select
              id="assignArea"
              [(ngModel)]="areaId"
              (ngModelChange)="filtersChanged()"
              [disabled]="disabled() || loading() || loadingAreas()"
            >
              <option [ngValue]="0">كل المناطق</option>
              @for (a of areas(); track a.id) {
                <option [ngValue]="a.id">{{ a.name }}</option>
              }
            </select>
          </div>
          <div>
            <label for="assignMerchant">تاجر الشحنات</label
            ><select
              id="assignMerchant"
              [(ngModel)]="merchantId"
              (ngModelChange)="filtersChanged()"
              [disabled]="disabled() || loading()"
            >
              <option [ngValue]="0">كل التجار</option>
              @for (m of merchants(); track m.id) {
                <option [ngValue]="m.id">{{ m.name }}</option>
              }
            </select>
          </div>
        </div>
        @if (lookupError()) {
          <p class="notice danger">{{ lookupError() }}</p>
        }
      }
      <label for="batchNumbers">أرقام التتبع (رقم في كل سطر)</label
      ><textarea
        id="batchNumbers"
        rows="3"
        [value]="numbers"
        (input)="numbers = $any($event.target).value"
        [disabled]="disabled() || loading()"
        dir="ltr"
      ></textarea>
      <div class="operation-actions">
        <button
          class="button secondary"
          (click)="addNumbers()"
          [disabled]="disabled() || loading() || !numbers.trim()"
        >
          إضافة أرقام التتبع
        </button>
      </div>
      <form class="scan-form" (ngSubmit)="page.set(1); search()">
        <label for="batchSearch">بحث لاختيار الشحنات</label>
        <div class="scan-input">
          <input
            id="batchSearch"
            name="query"
            [ngModelOptions]="{ standalone: true }"
            [(ngModel)]="query"
            maxlength="200"
            [disabled]="disabled() || loading()"
          /><button class="button secondary" [disabled]="disabled() || loading()">
            بحث الشحنات
          </button>
        </div>
      </form>
      @if (error()) {
        <p class="notice danger" role="alert">{{ error() }}</p>
      }
      <button
        type="button"
        class="multi-select-trigger"
        (click)="open.set(!open())"
        [disabled]="disabled()"
        [attr.aria-expanded]="open()"
        aria-controls="shipmentDropdown"
      >
        اختيار الشحنات · {{ chosen().size }} محددة <span>⌄</span>
      </button>
      @if (open()) {
        <div
          id="shipmentDropdown"
          class="multi-select-menu"
          role="group"
          aria-label="قائمة اختيار الشحنات"
        >
          <label class="multi-select-option"
            ><input
              type="checkbox"
              aria-label="اختيار كل نتائج الصفحة"
              [checked]="allChecked()"
              (change)="togglePage($any($event.target).checked)"
              [disabled]="disabled() || loading() || !items().length"
            />
            اختيار نتائج الصفحة الحالية</label
          >
          @for (s of items(); track s.id) {
            <label class="multi-select-option"
              ><input
                type="checkbox"
                [attr.aria-label]="'اختيار الشحنة ' + s.trackingNo"
                [checked]="chosen().has(s.id)"
                (change)="toggle(s, $any($event.target).checked)"
                [disabled]="disabled() || loading()"
              /><span
                ><strong
                  ><bdi>{{ s.trackingNo }}</bdi></strong
                ><small
                  >{{ s.customerName }} · فرع {{ s.branchId }} · {{ label(s.status) }}</small
                ></span
              ></label
            >
          } @empty {
            <p>{{ loading() ? 'جارٍ البحث…' : 'لا توجد شحنات مطابقة؛ ابحث أو غيّر الفلاتر.' }}</p>
          }
          <div class="operation-actions">
            <button
              class="button secondary"
              (click)="navigate(-1)"
              [disabled]="disabled() || loading() || page() === 1"
            >
              الصفحة السابقة</button
            ><span>صفحة {{ page() }} · {{ count() }} نتيجة</span
            ><button
              class="button secondary"
              (click)="navigate(1)"
              [disabled]="disabled() || loading() || page() * 25 >= count()"
            >
              الصفحة التالية
            </button>
          </div>
        </div>
      }
      <div class="selection-chips">
        @for (pair of chosen(); track pair[0]) {
          <button
            type="button"
            class="selection-chip"
            (click)="unselect(pair[0])"
            [disabled]="disabled()"
            [attr.aria-label]="'إزالة اختيار ' + pair[1]"
          >
            <bdi>{{ pair[1] }}</bdi> ×
          </button>
        }
      </div>
      <div class="operation-actions">
        <button
          class="button primary"
          (click)="addChosen()"
          [disabled]="disabled() || loading() || !chosen().size"
        >
          إضافة الشحنات المختارة
        </button>
      </div>
      <p class="muted">
        تحديد الكل يخص نتائج الصفحة الحالية. يمكنك الاحتفاظ بالاختيار بين الصفحات، بحد أقصى ١٠٠
        شحنة.
      </p>
    </section>
  `,
})
export class ShipmentPicker {
  heading = input('اختيار شحنة أو عدة شحنات');
  private host: ElementRef<HTMLElement> = inject(ElementRef);
  @HostListener('document:keydown.escape') closeDropdown() {
    if (this.open()) {
      this.open.set(false);
      this.host.nativeElement.querySelector<HTMLButtonElement>('.multi-select-trigger')?.focus();
    }
  }
  @HostListener('document:click', ['$event']) outside(event: MouseEvent) {
    if (!this.host.nativeElement.contains(event.target as Node)) this.open.set(false);
  }
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  private ops = inject(Operations);
  assignmentFilters = input(false);
  branchFilter = input(false);
  branchId = 0;
  branches = signal<{ branchId: number; name: string }[]>([]);
  scopeChange = output<void>();
  open = signal(false);
  governorateId = 0;
  areaId = 0;
  merchantId = 0;
  governors = signal<{ id: number; name: string }[]>([]);
  areas = signal<{ id: number; name: string }[]>([]);
  merchants = signal<{ id: number; name: string }[]>([]);
  lookupError = signal('');
  loadingAreas = signal(false);
  private areaGeneration = 0;
  private filtered: Shipment[] | null = null;
  disabled = input(false);
  add = output<string[]>();
  private numbersText = signal('');
  get numbers() {
    return this.numbersText();
  }
  set numbers(value: string) {
    this.numbersText.set(value);
  }
  query = '';
  items = signal<Shipment[]>([]);
  chosen = signal(new Map<number, string>());
  page = signal(1);
  count = signal(0);
  loading = signal(false);
  error = signal('');
  label = statusLabel;
  constructor() {
    effect(() => {
      if (this.assignmentFilters()) {
        if (this.branchFilter())
          this.ops
            .all<{ branchId: number; name: string }>('/api/v1/core/branches?isActive=true')
            .pipe(takeUntilDestroyed(this.destroy))
            .subscribe({
              next: (b) => this.branches.set(b),
              error: (e) => this.lookupError.set(cashError(e)),
            });
        this.ops
          .all<{ governorateId: number; nameAr: string | null; nameEn: string }>(
            '/api/v1/core/governorates?isActive=true',
          )
          .pipe(takeUntilDestroyed(this.destroy))
          .subscribe({
            next: (g) =>
              this.governors.set(
                g.map((x) => ({ id: x.governorateId, name: x.nameAr || x.nameEn })),
              ),
            error: (e) => this.lookupError.set(cashError(e)),
          });
        this.ops
          .all<{ id: number; name: string }>('/api/v1/parties/merchants?isActive=true')
          .pipe(takeUntilDestroyed(this.destroy))
          .subscribe({
            next: (m) => this.merchants.set(m),
            error: (e) => this.lookupError.set(cashError(e)),
          });
        this.loadAreas();
      }
    });
  }
  loadAreas() {
    const gen = ++this.areaGeneration;
    this.loadingAreas.set(true);
    this.areas.set([]);
    this.ops
      .all<{ areaId: number; nameAr: string | null; nameEn: string }>(
        `/api/v1/core/areas?isActive=true${this.governorateId ? '&governorateId=' + this.governorateId : ''}`,
      )
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (a) => {
          if (gen === this.areaGeneration) {
            this.areas.set(a.map((x) => ({ id: x.areaId, name: x.nameAr || x.nameEn })));
            this.loadingAreas.set(false);
          }
        },
        error: (e) => {
          if (gen === this.areaGeneration) {
            this.loadingAreas.set(false);
            this.lookupError.set(cashError(e));
          }
        },
      });
  }
  governorateChanged() {
    this.areaId = 0;
    this.loadAreas();
    this.filtersChanged();
  }
  filtersChanged() {
    this.chosen.set(new Map());
    this.items.set([]);
    this.filtered = null;
    this.count.set(0);
    this.page.set(1);
    this.scopeChange.emit();
  }
  unselect(id: number) {
    const next = new Map(this.chosen());
    next.delete(id);
    this.chosen.set(next);
  }
  search() {
    if (this.disabled() || this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.filtered = null;
    this.items.set([]);
    this.count.set(0);
    if (this.assignmentFilters()) {
      this.ops
        .all<Shipment>(
          `/api/v1/shipments?search=${encodeURIComponent(this.query.trim())}${this.merchantId ? '&merchantId=' + this.merchantId : ''}`,
        )
        .pipe(
          map((rows) =>
            rows.filter(
              (s) =>
                (!this.governorateId || s.governorateId === this.governorateId) &&
                (!this.areaId || s.areaId === this.areaId) &&
                (!this.branchId || s.branchId === this.branchId),
            ),
          ),
          takeUntilDestroyed(this.destroy),
        )
        .subscribe({
          next: (rows) => {
            this.filtered = rows;
            this.count.set(rows.length);
            this.items.set(rows.slice((this.page() - 1) * 25, this.page() * 25));
            this.loading.set(false);
            this.open.set(true);
          },
          error: (e) => {
            this.items.set([]);
            this.loading.set(false);
            this.error.set(cashError(e));
          },
        });
      return;
    }
    this.http
      .get<Page<Shipment>>('/api/v1/shipments', {
        params: { search: this.query.trim(), page: this.page(), pageSize: 25 },
      })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (p) => {
          this.items.set(p.items);
          this.count.set(p.totalCount);
          this.loading.set(false);
          this.open.set(true);
        },
        error: (e) => {
          this.items.set([]);
          this.loading.set(false);
          this.error.set(cashError(e));
        },
      });
  }
  toggle(s: Shipment, checked: boolean) {
    const next = new Map(this.chosen());
    if (checked) {
      if (next.size >= 100 && !next.has(s.id)) {
        this.error.set('الحد الأقصى ١٠٠ شحنة.');
        return;
      }
      next.set(s.id, s.trackingNo);
    } else next.delete(s.id);
    this.chosen.set(next);
  }
  allChecked() {
    return this.items().length > 0 && this.items().every((s) => this.chosen().has(s.id));
  }
  togglePage(checked: boolean) {
    for (const s of this.items()) this.toggle(s, checked);
  }
  navigate(d: number) {
    if (this.filtered) {
      this.page.update((p) => Math.max(1, p + d));
      this.items.set(this.filtered.slice((this.page() - 1) * 25, this.page() * 25));
      return;
    }
    this.page.update((p) => Math.max(1, p + d));
    this.search();
  }
  addNumbers() {
    const numbers = trackingNumbers(this.numbers);
    if (!numbers.length || numbers.length > 100) {
      this.error.set('أضف من رقم واحد إلى ١٠٠ رقم تتبع.');
      return;
    }
    if (
      this.assignmentFilters() &&
      (this.governorateId || this.areaId || this.merchantId || this.branchId)
    ) {
      void this.filteredNumbers(numbers);
      return;
    }
    this.add.emit(numbers);
    this.numbers = '';
  }
  addChosen() {
    this.add.emit([...this.chosen().values()]);
    this.chosen.set(new Map());
    this.open.set(false);
  }
  private async filteredNumbers(numbers: string[]) {
    if (this.loading()) return;
    this.loading.set(true);
    const accepted: string[] = [],
      rejected: string[] = [];
    for (const tracking of numbers) {
      try {
        const { shipment: s } = await firstValueFrom(this.ops.find(tracking));
        if (
          (!this.governorateId || s.governorateId === this.governorateId) &&
          (!this.areaId || s.areaId === this.areaId) &&
          (!this.merchantId || s.merchantId === this.merchantId) &&
          (!this.branchId || s.branchId === this.branchId)
        )
          accepted.push(tracking);
        else rejected.push(tracking);
      } catch {
        rejected.push(tracking);
      }
    }
    this.loading.set(false);
    if (accepted.length) this.add.emit(accepted);
    this.numbers = rejected.join('\n');
    this.error.set(
      rejected.length ? 'لم تُضف أرقام خارج الفلاتر أو غير موجودة: ' + rejected.join('، ') : '',
    );
  }
}
