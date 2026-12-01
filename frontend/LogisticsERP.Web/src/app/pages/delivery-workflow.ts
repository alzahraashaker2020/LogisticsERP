import { QrScanner } from '../shared/qr-scanner';
import { ActionExcelPanel } from '../shared/action-excel';
import { Component, DestroyRef, inject, signal, afterNextRender } from '@angular/core';
import { HttpClient, HttpResponse } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, forkJoin, map, of, switchMap } from 'rxjs';
import { Auth } from '../core/auth';
import { Operations, VersionedShipment, operationError } from '../core/operations';
import {
  Assignment,
  Attempt,
  DeliveryApi,
  deliveryResults,
  attemptValidation,
} from '../core/delivery';
import { statusLabel, statusTone } from '../core/models';
interface Party {
  id: number;
  name: string;
  branchId: number | null;
}
@Component({
  imports: [QrScanner, DatePipe, DecimalPipe, FormsModule, RouterLink, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">من المخزن إلى المستلم</span>
        <h1>الإسناد والتوصيل</h1>
        <p class="muted">إسناد الشحنة، تسليم العهدة، الخروج للتسليم وتسجيل المحاولات.</p>
      </div>
      <a class="button secondary" routerLink="/shipments">الشحنات</a>
      @if (auth.has('OPS_ASSIGNMENTS_CREATE')) {
        <a class="button primary" routerLink="/bulk-assignments">إسناد عدة شحنات</a>
      }
    </div>
    <section class="panel detail-card">
      <form (ngSubmit)="search()" class="scan-form">
        <label for="deliveryTracking">رقم تتبع الشحنة</label>
        <div class="scan-input">
          <input
            id="deliveryTracking"
            name="tracking"
            [value]="tracking"
            (input)="tracking = $any($event.target).value"
            dir="ltr"
            [readonly]="busy() || !formReady()"
          /><button class="button primary" type="submit" [disabled]="busy() || !tracking.trim()">
            قراءة الشحنة
          </button>
        </div>
      </form>
    </section>
<app-qr-scanner [disabled]="busy()" (scanned)="tracking=$event;search()"/>    <app-action-excel family="delivery" [disabled]="busy()" (busyChange)="busy.set($event)" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    @if (current(); as row) {
      <section class="panel detail-card shipment-panel">
        <div class="panel-heading">
          <div>
            <h2>
              <bdi>{{ row.shipment.trackingNo }}</bdi>
            </h2>
            <p>{{ row.shipment.customerName }} · فرع {{ row.shipment.branchId }}</p>
          </div>
          <span [class]="'badge large ' + tone(row.shipment.status)">{{
            label(row.shipment.status)
          }}</span>
        </div>
        <p class="muted">{{ row.shipment.customerAddress }}</p>
      </section>
      @if (auth.has('OPS_ASSIGNMENTS_CREATE')) {
        <section class="panel detail-card shipment-panel">
          <h2>إسناد الشحنة</h2>
          <div class="operation-form-grid">
            <div>
              <label for="assigneeType">نوع الطرف</label
              ><select
                id="assigneeType"
                [(ngModel)]="assigneeType"
                (ngModelChange)="assigneeId = 0; loadParties()"
                [disabled]="busy() || blocked()"
              >
                <option value="COURIER">مندوب</option>
                <option value="AGENT">وكيل</option>
              </select>
            </div>
            <div>
              <label for="assignee">المندوب أو الوكيل</label
              ><select
                id="assignee"
                [(ngModel)]="assigneeId"
                [disabled]="busy() || blocked() || partiesLoading()"
              >
                <option [ngValue]="0">اختر الطرف</option>
                @for (p of parties(); track p.id) {
                  <option [ngValue]="p.id">{{ p.name }}</option>
                }
              </select>
            </div>
          </div>
          <p class="muted">التغطية والتسعير يُتحقق منهما عند الإسناد، وتُثبّت التكلفة حينها.</p>
          <div class="operation-actions">
            <button
              class="button primary"
              (click)="assign()"
              [disabled]="busy() || blocked() || row.shipment.status !== 'SORTED' || !assigneeId"
            >
              تأكيد الإسناد
            </button>
            @if (row.shipment.status !== 'SORTED') {
              <span class="muted">الإسناد الجديد متاح بعد الفرز وبلا إسناد نشط.</span>
            }
          </div>
        </section>
      }
      @if (active(); as assignment) {
        <section class="panel detail-card shipment-panel">
          <h2>العهدة والإسناد الحالي</h2>
          <dl class="assignment-summary">
            <dt>الطرف</dt>
            <dd>
              {{ assignment.assigneeType === 'COURIER' ? 'مندوب' : 'وكيل' }} رقم
              {{ assignment.courierId ?? assignment.agentId }}
            </dd>
            <dt>حالة الإسناد</dt>
            <dd>
              {{
                assignment.status === 'PENDING'
                  ? 'في انتظار استلام العهدة'
                  : 'تم تأكيد استلام العهدة'
              }}
            </dd>
            <dt>التكلفة المثبتة</dt>
            <dd>
              @if (assignment.capturedFee !== null) {
                {{ assignment.capturedFee | number }} ج.م
              } @else {
                غير مسجلة
              }
            </dd>
          </dl>
          @if (assignment.status === 'PENDING') {
            <div class="operation-actions">
              @if (auth.has('OPS_ASSIGNMENTS_CONFIRM')) {
                <button class="button primary" (click)="confirm()" [disabled]="busy() || blocked()">
                  تأكيد تسليم العهدة
                </button>
              }
            </div>
            @if (auth.has('OPS_ASSIGNMENTS_CANCEL')) {
              <label for="cancelReason">سبب إلغاء الإسناد قبل تسليم العهدة</label
              ><input
                id="cancelReason"
                [(ngModel)]="cancelReason"
                maxlength="1000"
                [disabled]="busy()"
              /><button
                class="button secondary"
                (click)="cancel()"
                [disabled]="busy() || blocked() || !cancelReason.trim()"
              >
                إلغاء الإسناد
              </button>
            }
          } @else {
            <p class="muted">تم تسليم العهدة؛ لا يتاح إلغاء هذا الإسناد.</p>
          }
        </section>
      }
      @if (auth.has('OPS_DELIVERY_DISPATCH')) {
        <section class="panel detail-card shipment-panel">
          <h2>الخروج للتسليم</h2>
          <p class="muted">يُسجّل الخروج بعد تأكيد استلام المندوب أو الوكيل للعهدة.</p>
          <button
            class="button primary"
            (click)="dispatch()"
            [disabled]="
              busy() ||
              blocked() ||
              !['RECEIVED_BY_COURIER', 'RECEIVED_BY_AGENT'].includes(row.shipment.status)
            "
          >
            تسجيل الخروج للتسليم
          </button>
        </section>
      }
      @if (auth.has('OPS_DELIVERY_ATTEMPTS_CREATE')) {
        <section class="panel detail-card shipment-panel">
          <h2>تسجيل محاولة التوصيل</h2>
          <div class="operation-form-grid">
            <div>
              <label for="deliveryResult">نتيجة المحاولة</label
              ><select id="deliveryResult" [(ngModel)]="result" [disabled]="busy() || blocked()">
                <option value="">اختر النتيجة</option>
                @for (r of results; track r[0]) {
                  <option [value]="r[0]">{{ r[1] }}</option>
                }
              </select>
            </div>
            @if (result === 'DELIVERED') {
              <div>
                <label for="receiver">اسم المستلم الفعلي</label
                ><input id="receiver" [(ngModel)]="receiver" maxlength="200" [disabled]="busy()" />
              </div>
            }
            @if (result === 'RESCHEDULE') {
              <div>
                <label for="schedule">موعد إعادة التوصيل</label
                ><input
                  id="schedule"
                  type="datetime-local"
                  [(ngModel)]="scheduled"
                  [disabled]="busy()"
                /><small class="muted">الموعد بتوقيت جهازك، ويُحفظ بتوقيت UTC.</small>
              </div>
            }
            <div class="span-two">
              <label for="attemptNotes">{{
                result === 'DELIVERED' ? 'ملاحظات (اختياري)' : 'تفاصيل المحاولة'
              }}</label
              ><input id="attemptNotes" [(ngModel)]="notes" maxlength="1000" [disabled]="busy()" />
            </div>
          </div>
          <div class="operation-actions">
            <button
              class="button primary"
              (click)="attempt()"
              [disabled]="
                busy() || blocked() || row.shipment.status !== 'OUT_FOR_DELIVERY' || !result
              "
            >
              حفظ محاولة التوصيل
            </button>
            @if (row.shipment.status !== 'OUT_FOR_DELIVERY') {
              <span class="muted">سجّل الخروج للتسليم أولًا.</span>
            }
          </div>
        </section>
      }
      @if (auth.has('OPS_ASSIGNMENTS_READ')) {
        <section class="panel shipment-panel">
          <div class="panel-heading"><h2>سجل الإسناد والعهدة</h2></div>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>الطرف</th>
                  <th>الحالة</th>
                  <th>وقت الإسناد</th>
                  <th>تأكيد العهدة</th>
                  <th>التكلفة</th>
                  <th>سبب الإلغاء</th>
                </tr>
              </thead>
              <tbody>
                @for (a of assignments(); track a.id) {
                  <tr>
                    <td>
                      {{ a.assigneeType === 'COURIER' ? 'مندوب' : 'وكيل' }}
                      {{ a.courierId ?? a.agentId }}
                    </td>
                    <td>
                      {{
                        a.status === 'PENDING'
                          ? 'بانتظار العهدة'
                          : a.status === 'CONFIRMED'
                            ? 'عهدة مؤكدة'
                            : 'ملغي'
                      }}
                    </td>
                    <td>{{ a.assignedAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                    <td>{{ a.receiptConfirmedAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                    <td>{{ a.capturedFee | number }} ج.م</td>
                    <td>{{ a.cancelReason || '—' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="6" class="table-empty">لا توجد إسنادات مسجلة.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
      @if (auth.has('OPS_DELIVERY_READ')) {
        <section class="panel shipment-panel">
          <div class="panel-heading"><h2>محاولات التوصيل</h2></div>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>المحاولة</th>
                  <th>النتيجة</th>
                  <th>وقت المحاولة</th>
                  <th>المستلم</th>
                  <th>التفاصيل</th>
                  <th>موعد إعادة التوصيل</th>
                </tr>
              </thead>
              <tbody>
                @for (a of attempts(); track a.id) {
                  <tr>
                    <td>{{ a.attemptNo }}</td>
                    <td>{{ resultNames[a.resultCode] ?? 'نتيجة أخرى' }}</td>
                    <td>{{ a.attemptAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                    <td>{{ a.receiverName || '—' }}</td>
                    <td>{{ a.notes || '—' }}</td>
                    <td>{{ a.scheduledAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="6" class="table-empty">لا توجد محاولات مسجلة.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
  `,
})
export class DeliveryWorkflow {
  auth = inject(Auth);
  private ops = inject(Operations);
  private api = inject(DeliveryApi);
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  current = signal<VersionedShipment | null>(null);
  assignments = signal<Assignment[]>([]);
  attempts = signal<Attempt[]>([]);
  parties = signal<Party[]>([]);
  partiesLoading = signal(false);
  busy = signal(false);
  blocked = signal(false);
  error = signal('');
  message = signal('');
  trackingValue = signal('');
  formReady = signal(false);
  get tracking() {
    return this.trackingValue();
  }
  set tracking(value: string) {
    this.trackingValue.set(value);
  }
  assigneeType: 'COURIER' | 'AGENT' = 'COURIER';
  assigneeId = 0;
  cancelReason = '';
  result = '';
  receiver = '';
  notes = '';
  scheduled = '';
  label = statusLabel;
  tone = statusTone;
  results = Object.entries(deliveryResults);
  resultNames = deliveryResults;
  private partyGeneration = 0;
  constructor() {
    afterNextRender(() => this.formReady.set(true));
    this.tracking = inject(ActivatedRoute).snapshot.queryParamMap.get('tracking') ?? '';
    if (this.tracking) this.search();
  }
  active() {
    return this.assignments()
      .slice()
      .reverse()
      .find((a) => a.status === 'PENDING' || a.status === 'CONFIRMED');
  }
  private read(row: VersionedShipment) {
    const id = row.shipment.id;
    return forkJoin({
      row: of(row),
      assignments: this.auth.has('OPS_ASSIGNMENTS_READ')
        ? this.api.assignments(id)
        : of([] as Assignment[]),
      attempts: this.auth.has('OPS_DELIVERY_READ') ? this.api.attempts(id) : of([] as Attempt[]),
    });
  }
  canLeave() { return !this.busy(); }
  search() {
    if (this.busy() || !this.tracking.trim()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.current.set(null);
    this.parties.set([]);
    this.assignments.set([]);
    this.attempts.set([]);
    ++this.partyGeneration;
    this.ops
      .find(this.tracking.trim())
      .pipe(
        switchMap((row) => this.read(row)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (data) => {
          this.apply(data);
          this.busy.set(false);
          this.blocked.set(false);
          this.result = '';
          this.notes = '';
          this.receiver = '';
          this.scheduled = '';
          this.loadParties();
        },
        error: (e) => {
          this.busy.set(false);
          this.error.set(operationError(e));
        },
      });
  }
  private apply(data: { row: VersionedShipment; assignments: Assignment[]; attempts: Attempt[] }) {
    this.current.set(data.row);
    this.assignments.set(data.assignments);
    this.attempts.set(data.attempts);
  }
  loadParties() {
    const row = this.current();
    const gen = ++this.partyGeneration;
    this.assigneeId = 0;
    this.parties.set([]);
    if (!row || !this.auth.has('OPS_ASSIGNMENTS_CREATE')) return;
    this.partiesLoading.set(true);
    const type = this.assigneeType;
    this.ops
      .all<Party>(`/api/v1/parties/${type === 'COURIER' ? 'couriers' : 'agents'}?isActive=true`)
      .pipe(
        switchMap((parties) =>
          type === 'COURIER'
            ? of(parties.filter((p) => p.branchId === row.shipment.branchId))
            : parties.length
              ? forkJoin(
                  parties.map((p) =>
                    this.http
                      .get<{ branchId: number; isActive: boolean }[]>(
                        `/api/v1/parties/agents/${p.id}/branches`,
                      )
                      .pipe(
                        map((links) =>
                          links.some((l) => l.isActive && l.branchId === row.shipment.branchId)
                            ? p
                            : null,
                        ),
                      ),
                  ),
                ).pipe(map((p) => p.filter((x): x is Party => x !== null)))
              : of([]),
        ),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (p) => {
          if (gen === this.partyGeneration) {
            this.parties.set(p);
            this.partiesLoading.set(false);
          }
        },
        error: (e) => {
          if (gen === this.partyGeneration) {
            this.partiesLoading.set(false);
            this.error.set(operationError(e));
          }
        },
      });
  }
  private act(request: Observable<HttpResponse<unknown>>, message: string) {
    const row = this.current();
    if (!row || this.busy() || this.blocked()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    request
      .pipe(
        switchMap(() => {
          this.message.set(message);
          this.blocked.set(true);
          return this.ops.detail(row.shipment.id).pipe(switchMap((fresh) => this.read(fresh)));
        }),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (data) => {
          this.apply(data);
          this.busy.set(false);
          this.blocked.set(false);
          this.cancelReason = '';
          this.result = '';
          this.receiver = '';
          this.notes = '';
          this.scheduled = '';
        },
        error: (e) => {
          this.busy.set(false);
          this.blocked.set(true);
          this.error.set(operationError(e) + ' أعد قراءة الشحنة وراجع حالتها قبل أي إجراء جديد.');
        },
      });
  }
  assign() {
    const row = this.current();
    if (
      row &&
      row.shipment.status === 'SORTED' &&
      this.assigneeId &&
      this.auth.has('OPS_ASSIGNMENTS_CREATE')
    )
      this.act(
        this.api.assign(row, this.assigneeType, this.assigneeId),
        'تم الإسناد وتثبيت تكلفة التوصيل.',
      );
  }
  confirm() {
    const row = this.current(),
      a = this.active();
    if (row && a?.status === 'PENDING' && this.auth.has('OPS_ASSIGNMENTS_CONFIRM'))
      this.act(this.api.confirm(row, a.id), 'تم تأكيد انتقال العهدة إلى الطرف المسند إليه.');
  }
  cancel() {
    const row = this.current(),
      a = this.active();
    if (
      row &&
      a?.status === 'PENDING' &&
      this.cancelReason.trim() &&
      this.cancelReason.length <= 1000 &&
      this.auth.has('OPS_ASSIGNMENTS_CANCEL')
    )
      this.act(this.api.cancel(row, a.id, this.cancelReason), 'تم إلغاء الإسناد قبل تسليم العهدة.');
  }
  dispatch() {
    const row = this.current();
    if (
      row &&
      ['RECEIVED_BY_COURIER', 'RECEIVED_BY_AGENT'].includes(row.shipment.status) &&
      this.auth.has('OPS_DELIVERY_DISPATCH')
    )
      this.act(this.api.dispatch(row), 'تم تسجيل الخروج للتسليم.');
  }
  attempt() {
    const row = this.current();
    if (
      !row ||
      row.shipment.status !== 'OUT_FOR_DELIVERY' ||
      !this.auth.has('OPS_DELIVERY_ATTEMPTS_CREATE')
    )
      return;
    const validation = attemptValidation(this.result, this.receiver, this.notes, this.scheduled);
    if (validation) {
      this.error.set(validation);
      return;
    }
    this.act(
      this.api.attempt(row, this.result, this.receiver, this.notes, this.scheduled),
      'تم تسجيل محاولة التوصيل وتحديث حالة الشحنة.',
    );
  }
}

