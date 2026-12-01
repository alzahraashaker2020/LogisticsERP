import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { finalize } from 'rxjs';
import { Auth, errorMessage } from '../core/auth';
import { Icon } from '../shared/icon';
@Component({
  imports: [ReactiveFormsModule, Icon],
  template: ` <main class="login-page">
    <section class="login-brand">
      <div class="brand">
        <span class="brand-mark"><app-icon name="box" /></span>
        <div><strong>لوجستكس</strong><small>LOGISTICS ERP</small></div>
      </div>
      <div class="login-story">
        <span class="eyebrow light">كل رحلة تبدأ بتنظيم</span>
        <h1>شحناتك تتحرك.<br />وأنت شايف الصورة كاملة.</h1>
        <p>من استلام الشحنة لحد تسليمها وتسوية حسابها؛ تفاصيل التشغيل في مكان واحد.</p>
        <div class="journey">
          <span><app-icon name="box" />استلام</span><i></i
          ><span><app-icon name="truck" />توصيل</span><i></i
          ><span><app-icon name="check" />تسليم</span>
        </div>
        <div class="story-note">
          <app-icon name="shield" />
          <div>
            <strong>شغل منظم، وصلاحيات واضحة</strong>
            <p>كل موظف يشوف البيانات والإجراءات المسموح له بيها.</p>
          </div>
        </div>
      </div>
      <span class="login-brand-footer">نظام إدارة عمليات الشحن والخدمات اللوجستية</span>
    </section>
    <section class="login-form-side">
      <div class="login-form-wrap">
        <div class="mobile-brand">
          <span class="brand-mark"><app-icon name="box" /></span> لوجستكس
        </div>
        <span class="eyebrow">أهلًا بعودتك</span>
        <h2>تسجيل الدخول</h2>
        <p class="muted">ادخل بيانات حسابك علشان تتابع شغلك.</p>
        @if (route.snapshot.queryParamMap.has('sessionExpired')) {
          <p class="notice" role="status">انتهت جلستك. سجّل الدخول مرة أخرى.</p>
        }
        @if (route.snapshot.queryParamMap.has('passwordChanged')) {
          <p class="notice success" role="status">
            تم تغيير كلمة المرور. سجّل الدخول بالكلمة الجديدة.
          </p>
        }
        @if (error()) {
          <p class="notice danger" role="alert">{{ error() }}</p>
        }
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label for="company">رقم الشركة</label
          ><input
            id="company"
            formControlName="companyId"
            type="number"
            min="1"
            inputmode="numeric"
            required
          />
          <label for="username">اسم المستخدم</label
          ><input
            id="username"
            formControlName="username"
            autocomplete="username"
            dir="ltr"
            placeholder="اسم المستخدم"
            required
          />
          <label for="password">كلمة المرور</label>
          <div class="password-field">
            <input
              id="password"
              formControlName="password"
              [type]="show() ? 'text' : 'password'"
              autocomplete="current-password"
              dir="ltr"
              required
            /><button
              type="button"
              class="icon-button"
              (click)="show.set(!show())"
              [attr.aria-label]="show() ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'"
              [attr.aria-pressed]="show()"
            >
              <app-icon name="eye" />
            </button>
          </div>
          @if (form.invalid && form.touched) {
            <p class="field-error">أدخل رقم شركة صحيح واسم المستخدم وكلمة المرور.</p>
          }
          <button class="button primary login-submit" type="submit" [disabled]="busy()">
            {{ busy() ? 'جارٍ تسجيل الدخول…' : 'تسجيل الدخول' }}<app-icon name="arrow" />
          </button>
        </form>
        <p class="login-help">محتاج مساعدة في الدخول؟ تواصل مع مسؤول النظام.</p>
        <div class="login-security">
          <app-icon name="shield" /> بيانات دخولك لا تُحفظ في المتصفح
        </div>
      </div>
      <footer>لوجستكس · إدارة أبسط لكل خطوة</footer>
    </section>
  </main>`,
})
export class Login {
  readonly auth = inject(Auth);
  readonly router = inject(Router);
  readonly route = inject(ActivatedRoute);
  readonly form = inject(FormBuilder).nonNullable.group({
    companyId: [1, [Validators.required, Validators.min(1), Validators.pattern(/^[1-9]\d*$/)]],
    username: ['', [Validators.required, Validators.maxLength(100)]],
    password: ['', Validators.required],
  });
  busy = signal(false);
  error = signal('');
  show = signal(false);
  submit() {
    if (this.busy()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.error.set('');
    this.busy.set(true);
    const v = this.form.getRawValue();
    this.auth
      .login(v.companyId, v.username.trim(), v.password)
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.form.controls.password.reset();
        }),
      )
      .subscribe({
        next: () => {
          const dest = this.route.snapshot.queryParamMap.get('returnUrl') ?? '/';
          if(this.auth.user()?.partyAccess){void this.router.navigateByUrl('/my-shipments');return;}
          void this.router.navigateByUrl(/^\/(shipments|profile)(\/|\?|$)/.test(dest) ? dest : '/');
        },
        error: (e) => this.error.set(errorMessage(e)),
      });
  }
}
