import { HttpErrorResponse, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { catchError, map, throwError } from 'rxjs';
export interface ApiResponse<T> {
  viewModel: T;
  statusCode: number;
  statusMessage: string;
}
export function unwrapApiResponse(body: unknown, status: number): unknown {
  if (
    body &&
    typeof body === 'object' &&
    'viewModel' in body &&
    'statusCode' in body &&
    'statusMessage' in body
  ) {
    const frame = body as ApiResponse<unknown>;
    if (frame.statusCode !== status || typeof frame.statusMessage !== 'string')
      throw new Error('Invalid API response status');
    return frame.viewModel;
  }
  return body;
}
export const apiResponseInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    map((event) =>
      event instanceof HttpResponse && req.url.startsWith('/api/v1/')
        ? event.clone({ body: unwrapApiResponse(event.body, event.status) })
        : event,
    ),
    catchError((error) =>
      error instanceof HttpErrorResponse && req.url.startsWith('/api/v1/')
        ? throwError(
            () =>
              new HttpErrorResponse({
                error: unwrapApiResponse(error.error, error.status),
                headers: error.headers,
                status: error.status,
                statusText: error.statusText,
                url: error.url || undefined,
              }),
          )
        : throwError(() => error),
    ),
  );
