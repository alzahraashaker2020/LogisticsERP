import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Auth } from './auth';
import { ReportsPage } from '../pages/reports';
import { Reports, reportPages, reportUrl, canReadReport } from './reports';
describe('Report scope and exports',()=>{
 it('requires report and resource permissions and all branches for financial reports',()=>{
  const grants=new Set(['REPORT_SHIPMENTS_READ','REPORT_COLLECTIONS_READ','REPORT_CASH_READ']);const auth={has:(p:string)=>grants.has(p),user:()=>({branchAccess:{allBranches:false}})} as Auth;
  expect(canReadReport(auth,reportPages.find(r=>r.kind==='shipments')!)).toBe(true);
  expect(canReadReport(auth,reportPages.find(r=>r.kind==='collections')!)).toBe(false);
  expect(canReadReport(auth,reportPages.find(r=>r.kind==='cash')!)).toBe(false);
 });
 it('keeps financial and operational paths separate',()=>{
  expect(reportUrl(reportPages.find(r=>r.kind==='statement')!,'123')).toBe('/api/v1/finance/accounts/123/statement');
  expect(reportUrl(reportPages.find(r=>r.kind==='statement')!,'123',true)).toBe('/api/v1/finance/report-exports/statement');
  expect(reportUrl(reportPages.find(r=>r.kind==='shipments')!,'',true)).toBe('/api/v1/reports/operations/shipments/export');
 });
 beforeEach(()=>TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting(),provideRouter([]),{provide:ActivatedRoute,useValue:{snapshot:{data:{kind:'shipments'}}}},{provide:Auth,useValue:{has:(p:string)=>['REPORT_SHIPMENTS_READ','REPORT_SHIPMENTS_EXPORT'].includes(p),user:()=>({branchAccess:{allBranches:true}})}}]}));
 afterEach(()=>TestBed.inject(HttpTestingController).verify());
 it('pagination and export retain applied filters when draft filters have changed',async()=>{
  const fixture=TestBed.createComponent(ReportsPage),page=fixture.componentInstance,http=TestBed.inject(HttpTestingController);
  http.expectOne(r=>r.url==='/api/v1/reports/operations/shipments').flush({items:[],totalCount:60,page:1,pageSize:25});await fixture.whenStable();
  page.gov='7';page.from='2026-10-01';page.to='2026-10-13';const first=page.load(1);
  const applied=http.expectOne(r=>r.url==='/api/v1/reports/operations/shipments');expect(applied.request.params.get('governorateId')).toBe('7');applied.flush({items:[],totalCount:60});await first;
  page.gov='8';const next=page.load(2);const request=http.expectOne(r=>r.url==='/api/v1/reports/operations/shipments');expect(request.request.params.get('governorateId')).toBe('7');expect(request.request.params.get('page')).toBe('2');request.flush({items:[],totalCount:60});await next;
  const download=page.download();const exported=http.expectOne('/api/v1/reports/operations/shipments/export?from=2026-10-01&to=2026-10-13&governorateId=7');expect(exported.request.params.has('page')).toBe(false);exported.flush(new Blob(['Unavailable']),{status:413,statusText:'Too large'});await download;expect(page.error()).toContain('10,000');
 });
 it('does not replace the displayed report when invalid or failed filters are submitted',async()=>{
  const fixture=TestBed.createComponent(ReportsPage),page=fixture.componentInstance,http=TestBed.inject(HttpTestingController);
  http.expectOne(r=>r.url==='/api/v1/reports/operations/shipments').flush({items:[{id:12}],totalCount:1});await fixture.whenStable();
  page.from='2026-10-13';page.to='2026-10-01';await page.load(1);http.expectNone('/api/v1/reports/operations/shipments');expect(page.items()[0]['id']).toBe(12);
  page.to='2026-10-14';const call=page.load(1);http.expectOne(r=>r.url==='/api/v1/reports/operations/shipments').flush('Denied',{status:403,statusText:'Forbidden'});await call;expect(page.items()[0]['id']).toBe(12);
 });
 it('financial export supplies the selected account and no pagination',()=>{
  const service=TestBed.inject(Reports),http=TestBed.inject(HttpTestingController);service.export(reportPages.find(r=>r.kind==='statement')!,'42',{from:'2026-10-01'}).subscribe();const req=http.expectOne(r=>r.url==='/api/v1/finance/report-exports/statement');expect(req.request.params.get('accountId')).toBe('42');expect(req.request.params.has('page')).toBe(false);req.flush(new Blob());
 });
});

