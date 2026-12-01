import { computed, inject, Injectable, signal } from '@angular/core';
import {
  HttpBackend,
  HttpClient,
  HttpErrorResponse,
  HttpInterceptorFn,
} from '@angular/common/http';
import { Router, CanActivateFn } from '@angular/router';
import { unwrapApiResponse } from './api-response';
import {
  catchError,
  finalize,
  map,
  Observable,
  shareReplay,
  switchMap,
  tap,
  throwError,
} from 'rxjs';
import { Tokens, User } from './models';
@Injectable({ providedIn: 'root' })
export class Auth {
  private http = inject(HttpClient);
  private raw = new HttpClient(inject(HttpBackend));
  private router = inject(Router);
  readonly tokens = signal<Tokens | null>(null);
  readonly user = signal<User | null>(null);
  readonly signedIn = computed(() => !!this.tokens() && !!this.user());
  private pendingRefresh?: Observable<Tokens>;
  private epoch = 0;
  has(permission: string) {
    return this.user()?.permissions.includes(permission) ?? false;
  }
  login(companyId: number, username: string, password: string) {
    const epoch = ++this.epoch;
    return this.raw.post<Tokens>('/api/v1/auth/login', { companyId, username, password }).pipe(
      map((body) => unwrapApiResponse(body, 200) as Tokens),
      tap((tokens) => {
        if (epoch === this.epoch) this.tokens.set(tokens);
      }),
      switchMap(() => this.http.get<User>('/api/v1/auth/me')),
      tap((user) => {
        if (epoch === this.epoch) this.user.set(user);
      }),
      catchError((error) => {
        if (epoch === this.epoch) this.clear();
        return throwError(() => error);
      }),
    );
  }
  refresh(): Observable<Tokens> {
    if (this.pendingRefresh) return this.pendingRefresh;
    const current = this.tokens(),
      epoch = this.epoch;
    if (!current) return throwError(() => new Error('No session'));
    this.pendingRefresh = this.raw
      .post<Tokens>('/api/v1/auth/refresh', { refreshToken: current.refreshToken })
      .pipe(
        map((body) => unwrapApiResponse(body, 200) as Tokens),
        tap((tokens) => {
          if (epoch !== this.epoch) throw new Error('Session changed');
          this.tokens.set(tokens);
        }),
        catchError((error) => {
          if (epoch === this.epoch) {
            this.clear();
            void this.router.navigate(['/login'], { queryParams: { sessionExpired: 1 } });
          }
          return throwError(() => error);
        }),
        finalize(() => {
          this.pendingRefresh = undefined;
        }),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    return this.pendingRefresh;
  }
  logout() {
    return this.http
      .post<void>('/api/v1/auth/logout', { refreshToken: this.tokens()?.refreshToken })
      .pipe(
        tap(() => {
          this.clear();
          void this.router.navigate(['/login']);
        }),
      );
  }
  clear() {
    ++this.epoch;
    this.tokens.set(null);
    this.user.set(null);
  }
  expired() {
    this.clear();
    void this.router.navigate(['/login'], { queryParams: { sessionExpired: 1 } });
  }
}
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/v1/')) return next(request);
  const auth = inject(Auth),
    token = auth.tokens()?.accessToken;
  return next(
    token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request,
  ).pipe(
    catchError((error) => {
      if (
        !(error instanceof HttpErrorResponse) ||
        error.status !== 401 ||
        !token ||
        request.url.startsWith('/api/v1/auth/login') ||
        request.url.startsWith('/api/v1/auth/refresh')
      )
        return throwError(() => error);
      return auth.refresh().pipe(
        switchMap((tokens) =>
          next(
            request.clone({ setHeaders: { Authorization: `Bearer ${tokens.accessToken}` } }),
          ).pipe(
            catchError((retryError) => {
              if (retryError instanceof HttpErrorResponse && retryError.status === 401)
                auth.expired();
              return throwError(() => retryError);
            }),
          ),
        ),
      );
    }),
  );
};
export const signedInGuard: CanActivateFn = (_route, state) =>
  inject(Auth).signedIn() ||
  inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
export const permissionGuard: CanActivateFn = (route) =>
  inject(Auth).has(route.data['permission']) || inject(Router).createUrlTree(['/access-denied']);
export const anyPermissionGuard: CanActivateFn = (route) => {
  const auth = inject(Auth);
  return (
    ((!route.data['requiresShipmentRead'] || auth.has('OPS_SHIPMENTS_READ')) &&
      (route.data['permissions'] as string[]).some((p) => auth.has(p))) ||
    inject(Router).createUrlTree(['/access-denied'])
  );
};
export const cashLeaveGuard = (component: { canLeave(): boolean }) => component.canLeave();
export function errorMessage(error: unknown) {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'تعذر الاتصال بالخدمة. تأكد من تشغيل الـAPI ثم حاول مرة أخرى.';
    if (error.status === 401)
      return 'تعذر التحقق من بيانات الدخول أو انتهت الجلسة. سجّل الدخول مجددًا.';
    if (error.status === 403) return 'لا توجد صلاحية لتنفيذ هذا الإجراء.';
    if (error.status === 404) return 'البيانات المطلوبة غير موجودة ضمن نطاق حسابك.';
    if (error.status === 429) return 'محاولات كثيرة في وقت قصير. انتظر قليلًا ثم حاول مجددًا.';
    if (error.status >= 500) return 'الخدمة غير متاحة الآن. حاول مرة أخرى بعد قليل.';
    if (error.status === 400) return 'راجع البيانات المدخلة وحاول مرة أخرى.';
  }
  return 'تعذر إتمام الطلب. حاول مرة أخرى.';
}

export const workspaceGuard:CanActivateFn=(_route,state)=>{const auth=inject(Auth),router=inject(Router);if(auth.user()?.partyAccess&&!/^\/(my-shipments|shipment-print|profile|access-denied)(\/|\?|$)/.test(state.url))return router.createUrlTree(['/my-shipments']);if(!auth.user()?.partyAccess&&state.url.startsWith('/my-shipments'))return router.createUrlTree(['/access-denied']);return true;};
