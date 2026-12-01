import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { finalize } from 'rxjs';
import {managedActions} from '../core/screen-actions';
import { Auth } from '../core/auth';
import {
  MasterData,
  MasterDefinition,
  MasterSnapshot,
  MasterRecord,
  MasterManual,
  MasterPreview,
  MasterOutcome,
  MasterField,
  masterStatus,
  masterError,
  downloadMasterFile,
} from '../core/master-data';
import { MasterMultiSelect } from '../shared/master-multi-select';
@Component({
  imports: [FormsModule, MasterMultiSelect],
  styles: [
    `
      .panel {
        padding: 24px;
        margin-block: 18px;
      }
      .operation-form-grid {
        align-items: end;
      }
      fieldset {
        border: 0;
        padding: 0;
        min-width: 0;
      }
      .operation-form-grid > label {
        display: flex;
        flex-direction: column;
        gap: 6px;
        min-width: 0;
      }
      .operation-form-grid > label > input,
      .operation-form-grid > label > select {
        width: 100%;
      }
      .operation-actions {
        gap: 12px;
        margin-block: 16px;
      }
      .operation-form-grid .button {
        align-self: end;
      }
      .file-input {
        display: block;
        margin-block: 12px;
      }
      .preview {
        max-height: 380px;
        overflow: auto;
      }
      .form-note {
        color: var(--muted);
        font-size: 12px;
      }
    `,
  ],
  template: `
    <div class="page-heading">
      <div>
        <p class="eyebrow">البيانات الأساسية</p>
        <h1>{{ definition()?.label || 'البيانات الأساسية' }}</h1>
        <p>إضافة يدوية أو Excel، مع التحقق ومنع تكرار الأكواد.</p>
      </div>
    </div>
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice" role="status">{{ message() }}</p>
    }
    @if (loading()) {
      <p aria-live="polite">جارٍ تحميل البيانات…</p>
    }
    @if (definition(); as d) {
      <section class="panel">
        <h2>السجلات الحالية</h2>
        <div class="operation-form-grid">
          <label
            >البحث<input
              [(ngModel)]="search"
              (ngModelChange)="page.set(1)"
              name="search"
              aria-label="بحث البيانات الأساسية"
              placeholder="الكود أو الاسم أو الهاتف" /></label
          ><label
            >الحالة<select
              [(ngModel)]="active"
              (ngModelChange)="page.set(1)"
              aria-label="حالة السجلات"
            >
              <option value="">الكل</option>
              <option value="true">نشط</option>
              <option value="false">غير نشط</option>
            </select></label
          ><button class="button" (click)="load()" [disabled]="locked()">تحديث البيانات</button>
          @if (can('CREATE')) {
            <button class="button primary" (click)="newRecord()" [disabled]="locked()">
              إضافة جديدة
            </button>
          }
        </div>
        <p>عدد النتائج: {{ filtered().length }}</p>
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>الكود</th>
                <th>الاسم</th>
                <th>الحالة</th>
                @if (kind === 'warehouses' || kind === 'couriers') {
                  <th>الفرع</th>
                }
                @if (canEdit()) {
                  <th>الإجراء</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of visible(); track row.id) {
                <tr>
                  <td dir="ltr">{{ row.values['code'] }}</td>
                  <td>{{ row.values['name'] }}</td>
                  <td>{{ row.values['isActive'] === 'true' ? 'نشط' : 'غير نشط' }}</td>
                  @if (kind === 'warehouses' || kind === 'couriers') {
                    <td>{{ row.values['branchCode'] }}</td>
                  }
                  @if (canEdit()) {
                    <td>
                      <button
                        class="button"
                        (click)="edit(row)"
                        [disabled]="locked()"
                        [attr.aria-label]="'تعديل ' + row.values['code']"
                      >
                        تعديل
                      </button>
                    </td>
                  }
                </tr>
              }
              @if (!visible().length) {
                <tr>
                  <td colspan="5">لا توجد سجلات مطابقة.</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="operation-actions">
          <button class="button" [disabled]="page() === 1" (click)="page.set(page() - 1)">
            السابق</button
          ><span>الصفحة {{ page() }}</span
          ><button
            class="button"
            [disabled]="page() * 20 >= filtered().length"
            (click)="page.set(page() + 1)"
          >
            التالي
          </button>
        </div>
      </section>
      @if (canManage()&&(editing()||can('CREATE'))) {
        <section class="panel">
          <h2>{{ editing() ? 'تعديل السجل' : 'إضافة سجل' }}</h2>
          <form (ngSubmit)="save()">
            <fieldset [disabled]="locked()">
              <div class="operation-form-grid">
                @for (field of d.fields; track field.key) {
                  @if (field.type === 'branches' || field.type === 'coverage') {
                    <div>
                      <app-master-multi-select
                        [label]="field.label"
                        [options]="options(field)"
                        [selected]="selections(field.key)"
                        [disabled]="locked()||fieldDisabled(field)"
                        (selection)="draft[field.key] = $event.join(';')"
                      />
                    </div>
                  } @else if (field.type === 'boolean') {
                    <label
                      >{{ field.label
                      }}<select
                        [(ngModel)]="draft[field.key]"
                        [name]="field.key"
                        [attr.aria-label]="field.label"
                        [disabled]="fieldDisabled(field)"
                      >
                        <option value="true">نعم</option>
                        <option value="false">لا</option>
                      </select></label
                    >
                  } @else if (field.type === 'branch') {
                    <label
                      >{{ field.label
                      }}<select
                        [(ngModel)]="draft[field.key]"
                        [name]="field.key"
                        [attr.aria-label]="field.label"
                        [disabled]="fieldDisabled(field)"
                        [required]="field.required"
                        
                      >
                        <option value="">
                          {{ field.required ? 'اختر فرعًا' : 'بدون اختيار' }}
                        </option>
                        @for (option of options(field); track option.value) {
                          <option
                            [value]="option.value"
                            [disabled]="!option.isActive && draft[field.key] !== option.value"
                          >
                            {{ option.label }}
                          </option>
                        }
                      </select></label
                    >
                  } @else {
                    <label
                      >{{ field.label
                      }}<input
                        [(ngModel)]="draft[field.key]"
                        [name]="field.key"
                        [attr.aria-label]="field.label"
                        [disabled]="fieldDisabled(field)"
                        [maxlength]="field.maxLength"
                        [required]="field.required"
                        [readonly]="field.key === 'code' && !!editing()"
                        [type]="field.key === 'email' ? 'email' : 'text'"
                    /></label>
                  }
                }
              </div>
              <p class="form-note">
                الكود ثابت بعد الإنشاء. مسح قيمة اختيارية من النموذج يزيلها عند الحفظ. تغيير روابط
                الفروع والتغطية يحتاج سجلًا نشطًا.
              </p>
              <div class="operation-actions">
                <button class="button primary">{{ busy() ? 'جارٍ الحفظ…' : 'حفظ السجل' }}</button
                ><button class="button" type="button" (click)="newRecord()">إلغاء التعديل</button>
              </div>
            </fieldset>
          </form>
          @if (pendingManual()) {
            <button class="button primary" (click)="retryManual()" [disabled]="busy()">
              إعادة نفس طلب الحفظ
            </button>
          }
        </section>
        }
        @if(can('IMPORT')||can('EXPORT')){<section class="panel">
          <h2>استيراد Excel</h2>
          <p>
            نزّل القالب بالبيانات الحالية والاختيارات. الصفوف المطابقة بلا تغيير لن تتكرر، والصفوف
            المعدلة تُحدّث. الخلية الاختيارية الفارغة تحافظ على قيمتها؛ استخدم [مسح] لإزالتها.
          </p>
          <button class="button" (click)="template()" [disabled]="locked()||!can('EXPORT')">
            تنزيل قالب Excel
          </button>
          <button class="button" (click)="template(true)" [disabled]="locked()||!can('IMPORT')">
            تنزيل قالب فارغ
          </button>
          <p class="form-note">
            القالب بالبيانات يشمل السجلات المطابقة للبحث والحالة أعلاه؛ القالب الفارغ مناسب لإضافة
            دفعة جديدة.
          </p>
          <label class="file-input"
            >ملف Excel<input
              type="file"
              accept=".xlsx"
              aria-label="ملف Excel"
              [disabled]="locked()||!can('IMPORT')"
              (change)="choose($event)"
              (click)="$any($event.target).value = ''"
          /></label>
          <button class="button primary" (click)="verify()" [disabled]="locked() || !file || !can('IMPORT')">
            التحقق من الملف
          </button>
          @if (file) {
            <p class="form-note">الملف المختار: {{ file.name }}</p>
          }
          <p class="form-note">
            حد أقصى 2000 صف و8 ميجابايت. الفروع والتغطية تقبل عدة أكواد مفصولة بـ ; في Excel،
            واختيارًا متعددًا من الواجهة.
          </p>
          @if (preview(); as p) {
            <h3>معاينة قبل الحفظ</h3>
            <p>
              جديد: {{ countPreview('NEW') }} · تعديل: {{ countPreview('UPDATE') }} · بدون تغيير:
              {{ countPreview('UNCHANGED') }} · أخطاء: {{ countPreview('ERROR') }} · مكرر مطابق:
              {{ countPreview('DUPLICATE') }}
            </p>
            <div class="table-wrap preview">
              <table>
                <thead>
                  <tr>
                    <th>الصف</th>
                    <th>الكود</th>
                    <th>النتيجة</th>
                    <th>التفاصيل</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of p.rows; track row.input.row) {
                    <tr>
                      <td>{{ row.input.row }}</td>
                      <td>{{ row.values['code'] }}</td>
                      <td>{{ status[row.status] }}</td>
                      <td>{{ row.message || '—' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <button
              class="button primary"
              (click)="commit()"
              [disabled]="busy() || !!pendingManual() || (outcome() && !unknownImport())"
            >
              {{ unknownImport() ? 'إعادة نفس طلب الاستيراد' : 'حفظ الصفوف السليمة' }}
            </button>
          }
          @if (outcome(); as result) {
            <h3>نتيجة الحفظ</h3>
            <p>
              تمت الإضافة: {{ countResult('CREATED') }} · تم التعديل: {{ countResult('UPDATED') }} ·
              بدون تغيير: {{ countResult('UNCHANGED') }} · لم تُحفظ: {{ countResult('ERROR') }}
            </p>
            <div class="table-wrap preview">
              <table>
                <thead>
                  <tr>
                    <th>الصف</th>
                    <th>النتيجة</th>
                    <th>التفاصيل</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of result.rows; track row.row) {
                    <tr>
                      <td>{{ row.row }}</td>
                      <td>{{ status[row.status] }}</td>
                      <td>{{ row.message || '—' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (result.errorsToken) {
              <button class="button" (click)="errorsFile()" [disabled]="busy()">
                تنزيل الصفوف التي لم تُحفظ
              </button>
            }
            <p>
              صحح ملف الأخطاء وارفعه من جديد. الصفوف ذات النتيجة غير المؤكدة لا تضاف لملف الأخطاء؛
              أعد نفس طلب الاستيراد لتأكيدها.
            </p>
          }
        </section>
      }
    }
  `,
})
export class MasterDataPage {
  private api = inject(MasterData);
  private auth = inject(Auth);
  private destroy = inject(DestroyRef);
  readonly kind = inject(ActivatedRoute).snapshot.data['kind'] as string;
  definition = signal<MasterDefinition | null>(null);
  snapshot = signal<MasterSnapshot>({ records: [], branches: [], coverage: [] });
  editing = signal<MasterRecord | null>(null);
  preview = signal<MasterPreview | null>(null);
  outcome = signal<MasterOutcome | null>(null);
  pendingManual = signal<MasterManual | null>(null);
  busy = signal(false);
  saving = signal(false);
  loading = signal(false);
  error = signal('');
  message = signal('');
  unknownImport = signal(false);
  page = signal(1);
  status = masterStatus;
  draft: Record<string, string> = {};
  search = '';
  active = '';
  file?: File;
  constructor() {
    this.load();
  }
  canManage() {
    return ['CREATE','UPDATE','ACTIVATE','BRANCHES','COVERAGE'].some(a=>this.can(a));
  }
  can(action:string){const d=this.definition();return !!d&&this.auth.has(d.managePermission.replace(/_MANAGE$/,'_'+action));}
  canEdit(){return ['UPDATE','ACTIVATE','BRANCHES','COVERAGE'].some(a=>this.can(a));}
  fieldDisabled(field:MasterField){if(!this.editing())return !this.can('CREATE');if(field.key==='branchCode')return true;return !this.can(field.key==='isActive'?'ACTIVATE':field.type==='branches'||field.key==='defaultBranchCode'?'BRANCHES':field.type==='coverage'?'COVERAGE':'UPDATE');}
  locked() {
    return this.busy() || this.loading() || !!this.pendingManual() || this.unknownImport();
  }
  canLeave() {
    return (
      (!this.saving() && !this.pendingManual() && !this.unknownImport()) ||
      window.confirm(
        'هناك طلب لم يتم تأكيد نتيجته. مغادرة الصفحة تفقد إمكانية إعادة نفس الطلب من هذه الشاشة. هل تريد المغادرة؟',
      )
    );
  }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent) {
    if (this.saving() || this.pendingManual() || this.unknownImport()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }
  load() {
    if (this.busy() || this.pendingManual() || this.unknownImport()) return;
    this.read();
  }
  private read() {
    this.loading.set(true);
    this.api
      .all(this.kind)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (data) => {
          this.definition.set(data.definition);
          this.snapshot.set(data.snapshot);
          if (!this.editing()) this.resetDraft();
        },
        error: (e) => this.error.set(masterError(e)),
      });
  }
  private resetDraft() {
    this.draft = Object.fromEntries(
      (this.definition()?.fields ?? []).map((f) => [
        f.key,
        f.key === 'isActive' ? 'true' : f.type === 'boolean' ? 'false' : '',
      ]),
    );
  }
  newRecord() {
    if (this.locked()) return;
    this.editing.set(null);
    this.resetDraft();
    this.error.set('');
    this.message.set('');
  }
  edit(row: MasterRecord) {
    if (this.locked()) return;
    this.editing.set(row);
    this.draft = { ...row.values };
    this.error.set('');
    this.message.set('');
  }
  options(field: MasterField) {
    return field.type === 'coverage' ? this.snapshot().coverage : this.snapshot().branches;
  }
  selections(key: string) {
    return (this.draft[key] ?? '').split(';').filter(Boolean);
  }
  filtered() {
    const query = this.search.trim().toLowerCase();
    return this.snapshot().records.filter(
      (r) =>
        (!this.active || r.values['isActive'] === this.active) &&
        (!query || Object.values(r.values).some((v) => v.toLowerCase().includes(query))),
    );
  }
  visible() {
    return this.filtered().slice((this.page() - 1) * 20, this.page() * 20);
  }
  save() {
    if (this.locked() || !this.canManage()) return;
    const values = { ...this.draft };
    for (const f of this.definition()!.fields)
      if (!f.required && f.type !== 'boolean' && !values[f.key]) values[f.key] = '[مسح]';
    const edit = this.editing();
    this.pendingManual.set({
      values,
      requestId: crypto.randomUUID(),
      ...(edit ? { id: edit.id, version: edit.version } : {}),
    });
    this.retryManual();
  }
  retryManual() {
    const request = this.pendingManual();
    if (!request || this.busy()) return;
    this.busy.set(true);
    this.saving.set(true);
    this.error.set('');
    this.api
      .save(this.kind, request)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => {
          this.busy.set(false);
          this.saving.set(false);
        }),
      )
      .subscribe({
        next: (result) => {
          if (result.status === 'UNKNOWN') {
            this.error.set(result.message ?? 'أعد نفس الطلب.');
            return;
          }
          this.pendingManual.set(null);
          this.message.set(this.status[result.status]);
          this.editing.set(null);
          this.read();
        },
        error: (e) => {
          this.error.set(masterError(e, true));
          if (e instanceof HttpErrorResponse && e.status > 0 && e.status < 500)
            this.pendingManual.set(null);
        },
      });
  }
  template(empty = false) {
    if (this.locked()) return;
    this.busy.set(true);
    const params: Record<string, string> = {};
    if (empty) params['empty'] = 'true';
    else {
      if (this.search.trim()) params['search'] = this.search.trim();
      if (this.active) params['isActive'] = this.active;
    }
    this.api
      .template(this.kind, params)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (blob) => downloadMasterFile(blob, this.kind + '-template.xlsx'),
        error: (e) => this.error.set(masterError(e)),
      });
  }
  choose(event: Event) {
    if (this.locked()) return;
    this.file = (event.target as HTMLInputElement).files?.[0];
    this.preview.set(null);
    this.outcome.set(null);
    this.error.set('');
    this.message.set('');
  }
  verify() {
    if (this.locked() || !this.file) return;
    if (!this.file.name.toLowerCase().endsWith('.xlsx') || this.file.size > 8_000_000) {
      this.error.set('اختر ملف .xlsx بحد أقصى 8 ميجابايت.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.preview.set(null);
    this.outcome.set(null);
    this.api
      .verify(this.kind, this.file)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (preview) => this.preview.set(preview),
        error: (e) => this.error.set(masterError(e)),
      });
  }
  commit() {
    const preview = this.preview();
    if (
      !preview ||
      this.busy() ||
      this.pendingManual() ||
      (this.outcome() && !this.unknownImport())
    )
      return;
    this.busy.set(true);
    this.saving.set(true);
    this.error.set('');
    this.api
      .import(this.kind, preview.token)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => {
          this.busy.set(false);
          this.saving.set(false);
        }),
      )
      .subscribe({
        next: (outcome) => {
          this.outcome.set(outcome);
          this.unknownImport.set(outcome.rows.some((x) => x.status === 'UNKNOWN'));
          if (!this.unknownImport()) this.read();
        },
        error: (e) => {
          this.error.set(masterError(e, true));
          this.unknownImport.set(
            !(e instanceof HttpErrorResponse) || e.status === 0 || e.status >= 500,
          );
        },
      });
  }
  errorsFile() {
    const token = this.outcome()?.errorsToken;
    if (!token || this.busy()) return;
    this.busy.set(true);
    this.api
      .errors(this.kind, token)
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (blob) => downloadMasterFile(blob, this.kind + '-not-saved.xlsx'),
        error: (e) => this.error.set(masterError(e)),
      });
  }
  countPreview(status: string) {
    return this.preview()?.rows.filter((x) => x.status === status).length ?? 0;
  }
  countResult(status: string) {
    return this.outcome()?.rows.filter((x) => x.status === status).length ?? 0;
  }
}
