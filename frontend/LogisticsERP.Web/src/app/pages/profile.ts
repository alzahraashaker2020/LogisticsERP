import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { finalize } from 'rxjs';
import { Auth, errorMessage } from '../core/auth';
import { Icon } from '../shared/icon';
@Component({
  imports: [ReactiveFormsModule, Icon],
  template: ` <div class="page-heading">
      <div>
        <span class="eyebrow">حسابك في لوجستكس</span>
        <h1>الملف الشخصي</h1>
        <p class="muted">بيانات حسابك ونطاق الوصول.</p>
      </div>
    </div>
    <div class="detail-grid">
      <section class="panel detail-card">
        <h2><app-icon name="user" />بيانات الحساب</h2>
        <dl>
          <dt>اسم المستخدم</dt>
          <dd>
            <bdi>{{ auth.user()?.username }}</bdi>
          </dd>
          <dt>الشركة</dt>
          <dd>شركة رقم {{ auth.user()?.companyId }}</dd>
          <dt>نطاق الفروع</dt>
          <dd>
            {{
              auth.user()?.branchAccess?.allBranches
                ? 'كل فروع الشركة'
                : auth.user()?.branchAccess?.branchId
                  ? 'فرع رقم ' + auth.user()?.branchAccess?.branchId
                  : 'لا يوجد فرع مخصص'
            }}
          </dd>
          <dt>الصلاحيات الممنوحة</dt>
          <dd>{{ auth.user()?.permissions?.length }}</dd>
        </dl>
        <p class="muted">لتعديل صلاحياتك أو فرعك، تواصل مع مسؤول النظام.</p>
      </section>
      <section class="panel detail-card">
        <h2><app-icon name="lock" />تغيير كلمة المرور</h2>
        <p class="muted">بعد التغيير هتحتاج تسجّل الدخول مرة أخرى على أجهزتك.</p>
        @if (error()) {
          <p class="notice danger" role="alert">{{ error() }}</p>
        }
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label for="currentPassword">كلمة المرور الحالية</label
          ><input
            id="currentPassword"
            type="password"
            formControlName="currentPassword"
            autocomplete="current-password"
            dir="ltr"
          /><label for="newPassword">كلمة المرور الجديدة</label
          ><input
            id="newPassword"
            type="password"
            formControlName="newPassword"
            autocomplete="new-password"
            dir="ltr"
          /><small class="muted">١٢–١٢٨ حرفًا، تشمل حرفًا كبيرًا وصغيرًا ورقمًا ورمزًا.</small
          ><label for="confirmPassword">تأكيد كلمة المرور الجديدة</label
          ><input
            id="confirmPassword"
            type="password"
            formControlName="confirmPassword"
            autocomplete="new-password"
            dir="ltr"
          />
          @if (form.touched && form.invalid) {
            <p class="field-error">راجع متطلبات كلمة المرور واملأ كل الحقول.</p>
          }
          <button type="submit" class="button primary" [disabled]="busy()">
            {{ busy() ? 'جارٍ الحفظ…' : 'تغيير كلمة المرور' }}
          </button>
        </form>
      </section>
    </div>`,
})
export class Profile {
  auth = inject(Auth);
  private http = inject(HttpClient);
  private router = inject(Router);
  error = signal('');
  busy = signal(false);
  form = inject(FormBuilder).nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: [
      '',
      [
        Validators.required,
        Validators.minLength(12),
        Validators.maxLength(128),
        Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).+$/),
      ],
    ],
    confirmPassword: ['', Validators.required],
  });
  submit() {
    if (this.busy()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    if (v.newPassword !== v.confirmPassword) {
      this.error.set('كلمة المرور الجديدة وتأكيدها غير متطابقين.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.http
      .post<void>('/api/v1/auth/change-password', {
        currentPassword: v.currentPassword,
        newPassword: v.newPassword,
      })
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.form.reset();
        }),
      )
      .subscribe({
        next: () => {
          this.auth.clear();
          void this.router.navigate(['/login'], { queryParams: { passwordChanged: 1 } });
        },
        error: (e) => this.error.set(errorMessage(e)),
      });
  }
}
