import { QrScanner } from '../shared/qr-scanner';
import { ShipmentExcelPanel } from '../shared/shipment-excel';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, concatMap, finalize, from, map, of } from 'rxjs';
import {
  Operations,
  VersionedShipment,
  Warehouse,
  operationError,
  sortingReasons,
} from '../core/operations';
import { statusLabel } from '../core/models';

interface QueueRow extends VersionedShipment {
  result: 'pending' | 'accepted' | 'rejected' | 'uncertain';
  message: string;
}
@Component({
  imports: [QrScanner, FormsModule, RouterLink, ShipmentExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">عمليات المخزن</span>
        <h1>{{ sorting ? 'فرز الشحنات' : 'استلام الشحنات' }}</h1>
        <p class="muted">
          {{
            sorting
              ? 'الفرز يقبل الشحنات الصالحة ويعرض أسباب رفض الباقي.'
              : 'سجّل انتقال الشحنات من التاجر إلى عهدة المخزن.'
          }}
        </p>
      </div>
      <a class="button secondary" routerLink="/shipments">الشحنات</a>
    </div>
<app-qr-scanner [disabled]="busy()||adding()" (scanned)="scan=$event;add()"/>    <app-shipment-excel [kind]="sorting ? 'sorting' : 'receiving'" [disabled]="busy() || adding()" (busyChange)="busy.set($event)" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    <section class="panel detail-card">
      <div class="operation-form-grid">
        <div>
          <label for="warehouse">المخزن</label
          ><select id="warehouse" [(ngModel)]="warehouse" [disabled]="busy()">
            <option [ngValue]="0">اختر المخزن</option>
            @for (w of warehouses(); track w.warehouseId) {
              <option [ngValue]="w.warehouseId">
                {{ w.name }} · فرع {{ w.branchId }}{{ w.isDefault ? ' · افتراضي' : '' }}
              </option>
            }
          </select>
        </div>
        @if (!sorting) {
          <div>
            <label for="notes">ملاحظات الاستلام (اختياري)</label
            ><input id="notes" [(ngModel)]="notes" maxlength="1000" [disabled]="busy()" />
          </div>
        }
      </div>
      <form (ngSubmit)="add()" class="scan-form">
        <label for="scan">رقم التتبع أو مسح الباركود</label>
        <div class="scan-input">
          <input
            id="scan"
            name="scan"
            [(ngModel)]="scan"
            dir="ltr"
            maxlength="100"
            placeholder="رقم تتبع الشحنة"
            [disabled]="busy() || adding()"
          /><button
            type="submit"
            class="button primary"
            [disabled]="busy() || adding() || !scan.trim()"
          >
            {{ adding() ? 'جارٍ القراءة…' : 'إضافة للقائمة' }}
          </button>
        </div>
        <small class="muted">حتى ١٠٠ شحنة في القائمة. تُقرأ حالة كل شحنة عند إضافتها.</small>
      </form>
    </section>
    <section class="panel shipment-panel">
      <div class="panel-heading">
        <div>
          <h2>الشحنات المختارة</h2>
          <p>
            {{ rows().length }} شحنة · مقبول {{ count('accepted') }} · مرفوض
            {{ count('rejected') }} · نتيجة غير مؤكدة {{ count('uncertain') }}
          </p>
        </div>
        <button
          class="text-button"
          (click)="clear()"
          [disabled]="busy() || adding() || !rows().length"
        >
          مسح القائمة
        </button>
      </div>
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>رقم التتبع</th>
              <th>العميل</th>
              <th>الحالة المقروءة</th>
              <th>نتيجة العملية</th>
              <th>الإجراء</th>
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.shipment.id) {
              <tr>
                <td>
                  <bdi class="tracking">{{ row.shipment.trackingNo }}</bdi>
                </td>
                <td>{{ row.shipment.customerName }}</td>
                <td>{{ label(row.shipment.status) }}</td>
                <td>
                  <span
                    [class]="
                      'badge ' +
                      (row.result === 'accepted'
                        ? 'success'
                        : row.result === 'rejected'
                          ? 'danger'
                          : row.result === 'uncertain'
                            ? 'warning'
                            : 'info')
                    "
                    >{{
                      row.result === 'accepted'
                        ? sorting
                          ? 'تم الفرز'
                          : 'تم الاستلام'
                        : row.result === 'rejected'
                          ? sorting
                            ? 'لم تُفرز'
                            : 'لم تُستلم'
                          : row.result === 'uncertain'
                            ? 'تحقق من الحالة'
                            : 'في الانتظار'
                    }}</span
                  ><small class="row-message">{{ row.message }}</small>
                </td>
                <td>
                  @if (row.result === 'rejected' || row.result === 'uncertain') {
                    <button
                      class="text-button"
                      (click)="reread(row)"
                      [disabled]="busy() || adding()"
                    >
                      إعادة القراءة
                    </button>
                  }
                  <button
                    class="text-button"
                    (click)="remove(row.shipment.id)"
                    [disabled]="busy() || adding()"
                  >
                    إزالة
                  </button>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="5" class="table-empty">أضف أرقام التتبع لبدء العملية.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="operation-actions detail-card">
        <button
          class="button primary"
          (click)="submit()"
          [disabled]="busy() || adding() || !warehouse || !pending().length"
        >
          {{ busy() ? 'جارٍ التنفيذ…' : sorting ? 'تنفيذ الفرز' : 'تأكيد الاستلام' }}</button
        ><span class="muted">{{ pending().length }} شحنة في انتظار التنفيذ</span>
      </div>
    </section>
    @if (batch()) {
      <p class="notice success" role="status">
        تم إنشاء دفعة الفرز: <bdi>{{ batch() }}</bdi>
      </p>
    }
    @if (completed()) {
      <p class="notice" role="status">
        اكتملت العملية. الصفوف المرفوضة لم تُغيّر حالتها في النظام. راجع سبب الرفض وأعد قراءة الشحنة
        قبل إعادة المحاولة.
      </p>
    }
  `,
})
export class ShipmentWorkbench {
  sorting = inject(ActivatedRoute).snapshot.data['mode'] === 'sorting';
  private ops = inject(Operations);
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  rows = signal<QueueRow[]>([]);
  warehouses = signal<Warehouse[]>([]);
  error = signal('');
  busy = signal(false);
  adding = signal(false);
  completed = signal(false);
  batch = signal('');
  warehouse = 0;
  scan = '';
  notes = '';
  label = statusLabel;
  constructor() {
    this.ops
      .all<Warehouse>('/api/v1/core/warehouses?isActive=true')
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (w) => this.warehouses.set(w),
        error: (e) => this.error.set(operationError(e)),
      });
  }
  count(result: QueueRow['result']) {
    return this.rows().filter((r) => r.result === result).length;
  }
  canLeave() { return !this.busy() && !this.adding(); }
  pending() {
    return this.rows().filter((r) => r.result === 'pending');
  }
  add() {
    if (this.busy() || this.adding() || !this.scan.trim()) return;
    if (this.rows().length >= 100) {
      this.error.set('القائمة تقبل حتى ١٠٠ شحنة. نفّذ العملية أولًا.');
      return;
    }
    this.error.set('');
    this.adding.set(true);
    const tracking = this.scan.trim();
    this.ops
      .find(tracking)
      .pipe(
        finalize(() => this.adding.set(false)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (r) => {
          if (this.rows().some((x) => x.shipment.id === r.shipment.id)) {
            this.error.set('الشحنة موجودة في القائمة بالفعل.');
            return;
          }
          this.rows.update((rows) => [...rows, { ...r, result: 'pending', message: '' }]);
          this.scan = '';
          this.completed.set(false);
        },
        error: (e) => this.error.set(operationError(e)),
      });
  }
  remove(id: number) {
    if (!this.busy() && !this.adding())
      this.rows.update((rows) => rows.filter((r) => r.shipment.id !== id));
  }
  clear() {
    if (!this.busy() && !this.adding()) {
      this.rows.set([]);
      this.batch.set('');
      this.completed.set(false);
    }
  }
  reread(row: QueueRow) {
    if (this.busy() || this.adding()) return;
    this.adding.set(true);
    this.ops
      .detail(row.shipment.id)
      .pipe(
        finalize(() => this.adding.set(false)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (r) =>
          this.rows.update((rows) =>
            rows.map((x) =>
              x.shipment.id === r.shipment.id ? { ...r, result: 'pending', message: '' } : x,
            ),
          ),
        error: (e) => this.error.set(operationError(e)),
      });
  }
  private result(
    id: number,
    result: QueueRow['result'],
    message: string,
    data?: VersionedShipment,
  ) {
    this.rows.update((rows) =>
      rows.map((r) => (r.shipment.id === id ? { ...r, ...data, result, message } : r)),
    );
  }
  submit() {
    const rows = this.pending();
    if (this.busy() || this.adding() || !this.warehouse || !rows.length) return;
    this.busy.set(true);
    this.error.set('');
    this.completed.set(false);
    const warehouse = this.warehouse,
      notes = this.notes;
    if (this.sorting) {
      this.ops
        .sort(rows, warehouse)
        .pipe(finalize(() => this.busy.set(false)))
        .subscribe({
          next: (outcome) => {
            for (const id of outcome.acceptedShipmentIds)
              this.rows.update((current) =>
                current.map((r) =>
                  r.shipment.id === id
                    ? {
                        ...r,
                        shipment: { ...r.shipment, status: 'SORTED' },
                        result: 'accepted',
                        message: '',
                      }
                    : r,
                ),
              );
            for (const rejected of outcome.rejected)
              this.result(
                rejected.shipmentId,
                'rejected',
                sortingReasons[rejected.reason] ?? 'تعذر فرز الشحنة.',
              );
            this.batch.set(outcome.batch?.batchNo ?? '');
            this.completed.set(true);
          },
          error: (e) => {
            this.error.set(operationError(e));
            if (e.status === 0 || e.status >= 500)
              for (const r of rows)
                this.result(r.shipment.id, 'uncertain', 'راجع حالة الشحنة قبل إعادة المحاولة.');
          },
        });
    } else {
      from(rows)
        .pipe(
          concatMap((row) =>
            this.ops.receive(row, warehouse, notes).pipe(
              map((data) => ({ id: row.shipment.id, data, error: null })),
              catchError((error) => of({ id: row.shipment.id, data: null, error })),
            ),
          ),
          finalize(() => this.busy.set(false)),
        )
        .subscribe({
          next: (r) => {
            if (r.data) this.result(r.id, 'accepted', '', r.data);
            else
              this.result(
                r.id,
                r.error?.status === 0 || r.error?.status >= 500 ? 'uncertain' : 'rejected',
                operationError(r.error),
              );
          },
          complete: () => this.completed.set(true),
          error: (e) => this.error.set(operationError(e)),
        });
    }
  }
}

