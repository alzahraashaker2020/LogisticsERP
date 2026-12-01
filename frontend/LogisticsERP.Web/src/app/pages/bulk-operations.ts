import { ActionExcelPanel } from '../shared/action-excel';
import { ShipmentExcelPanel } from '../shared/shipment-excel';
import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin, of } from 'rxjs';
import { Auth } from '../core/auth';
import { Operations, VersionedShipment } from '../core/operations';
import { DeliveryApi, Attempt } from '../core/delivery';
import { Balance, Charge, CashApi, cashError, moneyCents, uncertain } from '../core/cash';
import { ShipmentPicker } from '../shared/shipment-picker';
interface Pending {
  kind: 'GOODS' | 'FEE';
  row: VersionedShipment;
  amount: number;
  requestId: string;
  referenceNo: string | null;
  deliveryAttemptId: number;
}
interface Entry {
  tracking: string;
  row?: VersionedShipment;
  balance?: Balance | null;
  charge?: Charge | null;
  attempt?: Attempt;
  selected: boolean;
  goods: string;
  fee: string;
  goodsDone: boolean;
  feeDone: boolean;
  assignmentDone: boolean;
  pending?: Pending;
  needsRead: boolean;
  outcome: string;
  note: string;
  capturedFee?: number;
}
@Component({
  imports: [FormsModule, DecimalPipe, RouterLink, ShipmentPicker, ShipmentExcelPanel, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">شحنة واحدة أو عدة شحنات</span>
        <h1>{{ mode === 'assignment' ? 'الإسناد الجماعي' : 'التحصيل الجماعي' }}</h1>
        <p class="muted">يُنفذ كل بند منفصلًا، مع قبول الصالح وإظهار مشكلة كل شحنة.</p>
      </div>
      <a
        class="button secondary"
        [routerLink]="mode === 'assignment' ? '/delivery' : '/collections'"
        >الشاشة الفردية والسجل</a
      >
    </div>
    @if(mode === 'assignment'){<app-shipment-excel kind="assignment" [disabled]="busy() || hasPending()" (busyChange)="busy.set($event)" />}
    @if(mode === 'cash'){<app-action-excel family="collections" [disabled]="busy() || hasPending()" (busyChange)="busy.set($event)" />}
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    <app-shipment-picker
      [disabled]="busy() || hasPending()"
      [assignmentFilters]="mode === 'assignment'"
      (scopeChange)="scopeChanged()"
      (add)="add($event)"
    />
    @if (mode === 'assignment') {
      <section class="panel detail-card shipment-panel">
        <h2>الطرف المسند إليه</h2>
        <div class="operation-form-grid">
          <div>
            <label for="bulkPartyType">نوع الطرف</label
            ><select
              id="bulkPartyType"
              [(ngModel)]="partyType"
              (ngModelChange)="loadParties()"
              [disabled]="busy()"
            >
              <option value="COURIER">مندوب</option>
              <option value="AGENT">وكيل</option>
            </select>
          </div>
          <div>
            <label for="bulkParty">المندوب أو الوكيل</label
            ><select id="bulkParty" [(ngModel)]="partyId" [disabled]="busy() || loadingParties()">
              <option [ngValue]="0">اختر الطرف</option>
              @for (p of parties(); track p.id) {
                <option [ngValue]="p.id">
                  {{ p.name }}{{ p.branchId ? ' · فرع ' + p.branchId : '' }}
                </option>
              }
            </select>
          </div>
        </div>
        <p class="muted">
          الخادم يتحقق لكل شحنة من الفرع والتغطية والسعر، ويثبّت التكلفة عند الإسناد.
        </p>
      </section>
    }
    <section class="panel shipment-panel">
      <div class="panel-heading">
        <h2>الشحنات المحددة</h2>
        <span>{{ entries().length }} شحنة</span>
      </div>
      <div class="table-wrap">
        <table class="bulk-results">
          <thead>
            <tr>
              <th>
                <input
                  type="checkbox"
                  aria-label="اختيار كل بنود التنفيذ"
                  [checked]="allSelected()"
                  (change)="selectAll($any($event.target).checked)"
                  [disabled]="busy() || hasPending()"
                />
              </th>
              <th>رقم التتبع</th>
              <th>العميل / الفرع</th>
              @if (mode === 'cash') {
                <th>البضاعة: المتبقي / التحصيل</th>
                <th>الشحن: المتبقي / التحصيل</th>
              } @else {
                <th>تكلفة الإسناد</th>
              }
              <th>النتيجة</th>
              <th>التفاصيل</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            @for (e of entries(); track e.tracking) {
              <tr>
                <td>
                  <input
                    type="checkbox"
                    [(ngModel)]="e.selected"
                    [attr.aria-label]="'تنفيذ الشحنة ' + e.tracking"
                    [disabled]="busy() || hasPending()"
                  />
                </td>
                <td>
                  <bdi>{{ e.tracking }}</bdi>
                </td>
                <td>
                  {{ e.row?.shipment?.customerName || '—' }} ·
                  {{ e.row?.shipment?.branchId || '—' }}
                </td>
                @if (mode === 'cash') {
                  <td>
                    {{ e.balance?.remainingAmount | number: '1.2-2'
                    }}<input
                      inputmode="decimal"
                      class="cash-line-amount"
                      [(ngModel)]="e.goods"
                      [attr.aria-label]="'تحصيل البضاعة ' + e.tracking"
                      [disabled]="
                        busy() || hasPending() || e.goodsDone || !auth.has('OPS_COLLECTIONS_CREATE')
                      "
                    />
                  </td>
                  <td>
                    {{ e.charge?.outstandingAmount | number: '1.2-2'
                    }}<input
                      inputmode="decimal"
                      class="cash-line-amount"
                      [(ngModel)]="e.fee"
                      [attr.aria-label]="'تحصيل الشحن ' + e.tracking"
                      [disabled]="
                        busy() ||
                        hasPending() ||
                        e.feeDone ||
                        !auth.has('OPS_SHIPPING_FEES_COLLECT')
                      "
                    />
                  </td>
                } @else {
                  <td>{{ e.capturedFee | number: '1.2-2' }}</td>
                }
                <td>{{ e.outcome }}</td>
                <td>
                  <span class="row-message"> {{ e.note }}</span>
                  @if (e.goodsDone) {
                    <small class="row-message">تم تحصيل البضاعة.</small>
                  }
                  @if (e.feeDone) {
                    <small class="row-message">تم تحصيل رسوم الشحن.</small>
                  }
                </td>
                <td>
                  <button class="text-link" (click)="reread(e)" [disabled]="busy() || hasPending()">
                    إعادة القراءة</button
                  ><button
                    class="text-link"
                    (click)="remove(e)"
                    [disabled]="busy() || hasPending()"
                  >
                    حذف
                  </button>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="8" class="table-empty">اختَر الشحنات أو أضف أرقام التتبع أولًا.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="operation-actions">
        <button
          class="button primary"
          (click)="execute()"
          [disabled]="
            busy() ||
            hasPending() ||
            !entries().length ||
            (mode === 'assignment' && (!partyId || !auth.has('OPS_ASSIGNMENTS_CREATE')))
          "
        >
          {{ mode === 'assignment' ? 'إسناد الشحنات المختارة' : 'تسجيل التحصيلات المختارة' }}
        </button>
        @if (hasPending()) {
          <button class="button secondary" (click)="resolve()" [disabled]="busy()">
            التحقق من التحصيلات غير المؤكدة
          </button>
        }
      </div>
      <p class="muted">
        {{
          mode === 'cash'
            ? 'اترك المبلغ فارغًا لتجاوز نوع التحصيل. الطلب الناجح لا يتكرر، والنتيجة غير المؤكدة يعاد التحقق منها بنفس مفتاح الطلب.'
            : 'الشحنة المرفوضة لا توقف باقي الإسنادات. أي نتيجة غير مؤكدة تحتاج إعادة القراءة قبل إجراء جديد.'
        }}
      </p>
    </section>
  `,
})
export class BulkOperations {
  scopeChanged() {
    if (this.mode === 'assignment' && !this.busy()) {
      this.entries.update((rows) => rows.filter((e) => e.assignmentDone));
      this.message.set('تغيرت الفلاتر؛ اختَر الشحنات المطابقة من جديد.');
    }
  }
  mode = inject(ActivatedRoute).snapshot.data['mode'] as 'assignment' | 'cash';
  auth = inject(Auth);
  private ops = inject(Operations);
  private cash = inject(CashApi);
  private delivery = inject(DeliveryApi);
  private destroy = inject(DestroyRef);
  private alive = true;
  entries = signal<Entry[]>([]);
  busy = signal(false);
  error = signal('');
  message = signal('');
  parties = signal<{ id: number; name: string; branchId?: number }[]>([]);
  loadingParties = signal(false);
  partyType: 'COURIER' | 'AGENT' = 'COURIER';
  partyId = 0;
  private generation = 0;
  constructor() {
    this.destroy.onDestroy(() => (this.alive = false));
    if (this.mode === 'assignment') void this.loadParties();
  }
  hasPending() {
    return this.entries().some((e) => !!e.pending);
  }
  allSelected() {
    return this.entries().length > 0 && this.entries().every((e) => e.selected);
  }
  selectAll(value: boolean) {
    if (!this.busy() && !this.hasPending()) {
      this.entries().forEach((e) => (e.selected = value));
      this.touch();
    }
  }
  private touch() {
    if (this.alive) this.entries.set([...this.entries()]);
  }
  @HostListener('window:beforeunload', ['$event']) unload(e: BeforeUnloadEvent) {
    if (this.busy() || this.hasPending()) e.preventDefault();
  }
  canLeave() {
    if (!this.auth.signedIn() || (!this.busy() && !this.hasPending())) return true;
    this.error.set('انتظر انتهاء التنفيذ أو تحقق من الطلبات غير المؤكدة قبل المغادرة.');
    return false;
  }
  async loadParties() {
    const gen = ++this.generation;
    this.partyId = 0;
    this.loadingParties.set(true);
    try {
      const parties = await firstValueFrom(
        this.ops.all<{ id: number; name: string; branchId?: number }>(
          `/api/v1/parties/${this.partyType === 'COURIER' ? 'couriers' : 'agents'}?isActive=true`,
        ),
      );
      if (this.alive && gen === this.generation) this.parties.set(parties);
    } catch (e) {
      if (this.alive && gen === this.generation) {
        this.parties.set([]);
        this.error.set(cashError(e));
      }
    } finally {
      if (this.alive && gen === this.generation) this.loadingParties.set(false);
    }
  }
  private async read(e: Entry) {
    const row = await firstValueFrom(this.ops.find(e.tracking));
    if (this.mode === 'cash') {
      const data = await firstValueFrom(
        forkJoin({
          balance: this.auth.has('OPS_COLLECTIONS_READ')
            ? this.cash.balance(row.shipment.id)
            : of(null),
          charge: this.auth.has('OPS_SHIPPING_FEES_READ')
            ? this.cash.charge(row.shipment.id)
            : of(null),
          attempts: this.auth.has('OPS_DELIVERY_READ')
            ? this.delivery.attempts(row.shipment.id)
            : of([] as Attempt[]),
        }),
      );
      e.balance = data.balance;
      e.charge = data.charge;
      e.attempt = data.attempts.find((a) => a.resultCode === 'DELIVERED');
    }
    e.row = row;
    e.needsRead = false;
  }
  async add(numbers: string[]) {
    if (this.busy() || this.hasPending()) return;
    const fresh = [...new Set(numbers.map((n) => n.toUpperCase()))].filter(
      (n) => !this.entries().some((e) => e.tracking.toUpperCase() === n),
    );
    if (this.entries().length + fresh.length > 100) {
      this.error.set('الحد الأقصى ١٠٠ شحنة في قائمة التنفيذ.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    for (const tracking of fresh) {
      if (!this.alive) break;
      const e: Entry = {
        tracking,
        selected: true,
        goods: '',
        fee: '',
        goodsDone: false,
        feeDone: false,
        assignmentDone: false,
        needsRead: true,
        outcome: 'جارٍ القراءة',
        note: '',
      };
      this.entries.update((rows) => [...rows, e]);
      try {
        await this.read(e);
        e.outcome = 'جاهزة للمراجعة';
      } catch (error) {
        e.outcome = 'لم تُقرأ';
        e.note = cashError(error);
      }
      this.touch();
    }
    if (this.alive) this.busy.set(false);
  }
  async reread(e: Entry) {
    if (this.busy() || this.hasPending()) return;
    this.busy.set(true);
    try {
      await this.read(e);
      e.note = 'تم تحديث الحالة؛ راجعها قبل التنفيذ.';
      e.outcome = e.assignmentDone ? 'تم الإسناد' : 'تمت القراءة';
    } catch (error) {
      e.needsRead = true;
      e.note = cashError(error);
    }
    this.touch();
    if (this.alive) this.busy.set(false);
  }
  remove(e: Entry) {
    if (!this.busy() && !this.hasPending())
      this.entries.update((rows) => rows.filter((r) => r !== e));
  }
  async execute() {
    if (this.busy() || this.hasPending()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    let done = 0,
      failed = 0,
      skipped = 0;
    for (const e of this.entries().filter((e) => e.selected)) {
      if (!this.alive) break;
      try {
        if (!e.row || e.needsRead) throw new Error('أعد قراءة الشحنة أولًا.');
        if (this.mode === 'assignment') {
          if (e.assignmentDone) {
            skipped++;
            continue;
          }
          if (!this.auth.has('OPS_ASSIGNMENTS_CREATE') || !this.partyId)
            throw new Error('اختَر الطرف وتحقق من صلاحية الإسناد.');
          if (e.row.shipment.status !== 'SORTED')
            throw new Error('الشحنة ليست في حالة الفرز المطلوبة للإسناد.');
          const response = await firstValueFrom(
            this.delivery.assign(e.row, this.partyType, this.partyId),
          );
          e.assignmentDone = true;
          e.outcome = 'تم الإسناد';
          e.capturedFee = (response.body as { assignment?: { capturedFee: number } })?.assignment
            ?.capturedFee;
          e.note = 'تم تثبيت تكلفة التوصيل.';
        } else {
          await this.collectRow(e);
          if (e.outcome === 'بدون طلب جديد') {
            skipped++;
            continue;
          }
          if (e.pending || e.needsRead) {
            failed++;
            continue;
          }
        }
        done++;
      } catch (error) {
        failed++;
        e.needsRead = true;
        e.outcome =
          uncertain(error) && !(error instanceof Error && !('status' in error))
            ? 'نتيجة غير مؤكدة'
            : 'لم تُنفذ';
        e.note = error instanceof Error && !('status' in error) ? error.message : cashError(error);
        if (e.goodsDone || e.feeDone) e.outcome = 'تم جزئيًا؛ تحتاج مراجعة';
      }
      this.touch();
    }
    if (this.alive) {
      this.busy.set(false);
      this.message.set(
        `انتهى التنفيذ: ${done} شحنة مكتملة، ${failed} شحنة تحتاج مراجعة، ${skipped} بدون طلب جديد.`,
      );
    }
  }
  private async collectRow(e: Entry) {
    const kinds = (['GOODS', 'FEE'] as const).filter((kind) =>
      kind === 'GOODS' ? e.goods.trim() && !e.goodsDone : e.fee.trim() && !e.feeDone,
    );
    if (!kinds.length) {
      e.outcome = 'بدون طلب جديد';
      e.note = 'أدخل مبلغًا للتحصيل، أو أن البنود السابقة سُجلت بالفعل.';
      return;
    }
    for (const kind of kinds) {
      if (!this.alive) return;
      const cents = moneyCents(kind === 'GOODS' ? e.goods : e.fee),
        cap = kind === 'GOODS' ? e.balance?.remainingAmount : e.charge?.outstandingAmount;
      if (!this.auth.has(kind === 'GOODS' ? 'OPS_COLLECTIONS_CREATE' : 'OPS_SHIPPING_FEES_COLLECT'))
        throw new Error('لا توجد صلاحية لهذا التحصيل.');
      if (cents === null || cap === undefined || cents > Math.round(cap * 100))
        throw new Error('مبلغ التحصيل غير صالح أو يتجاوز المتبقي.');
      if (kind === 'GOODS' && (e.row!.shipment.status !== 'DELIVERED' || !e.attempt))
        throw new Error('تحصيل البضاعة يحتاج تسليمًا ناجحًا وقراءة محاولاته.');
      if (kind === 'FEE' && (!e.charge?.holderType || e.charge.finalizedAt))
        throw new Error('رسوم الشحن غير متاحة للتحصيل الآن.');
      e.pending = {
        kind,
        row: e.row!,
        amount: cents / 100,
        deliveryAttemptId: e.attempt?.id ?? 0,
        requestId: crypto.randomUUID(),
        referenceNo: null,
      };
      await this.sendPending(e);
      if (e.pending || e.needsRead) return;
    }
    e.outcome = 'تم التحصيل';
    e.note = 'البضاعة ورسوم الشحن سُجلتا كلٌ على حدة حسب المبالغ المدخلة.';
    this.touch();
  }
  private async sendPending(e: Entry) {
    if (!this.alive) return;
    const p = e.pending!;
    try {
      await firstValueFrom(
        p.kind === 'GOODS' ? this.cash.collect(p.row, p) : this.cash.collectFee(p.row, p),
      );
      if (p.kind === 'GOODS') e.goodsDone = true;
      else e.feeDone = true;
      e.pending = undefined;
      e.needsRead = true;
      e.outcome = 'تم التحصيل';
      e.note = 'تم القيد؛ جارٍ تحديث الرصيد.';
      await this.read(e);
    } catch (error) {
      if (e.pending && !uncertain(error)) e.pending = undefined;
      e.needsRead = true;
      e.outcome = e.pending ? 'تحصيل غير مؤكد' : 'تحتاج مراجعة';
      e.note = cashError(error);
    }
    this.touch();
  }
  async resolve() {
    if (this.busy()) return;
    this.busy.set(true);
    for (const e of this.entries().filter((e) => e.pending)) {
      if (!this.alive) break;
      await this.sendPending(e);
    }
    if (this.alive) this.busy.set(false);
  }
}


