import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController,provideHttpClientTesting} from '@angular/common/http/testing';
import {ShipmentExcel} from './shipment-excel';
describe('Shipment Excel boundary',()=>{
 it('exports the selected filters without treating zero as a filter and uploads multipart',()=>{
  TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting()]});const service=TestBed.inject(ShipmentExcel),http=TestBed.inject(HttpTestingController);
  service.template('sorting',false,{branchId:7,governorateId:0,merchantId:9}).subscribe();const template=http.expectOne(r=>r.url==='/api/v1/shipment-excel/sorting/template');expect(template.request.params.get('branchId')).toBe('7');expect(template.request.params.get('merchantId')).toBe('9');expect(template.request.params.has('governorateId')).toBe(false);expect(template.request.responseType).toBe('blob');template.flush(new Blob());
  const file=new File(['sheet'],'shipments.xlsx');service.verify('creation',file).subscribe();const upload=http.expectOne('/api/v1/shipment-excel/creation/verify');expect(upload.request.body.get('file')).toBe(file);expect(upload.request.headers.has('Content-Type')).toBe(false);upload.flush({token:'plan',rows:[]});http.verify();
 });
 it('retries the same verified operation token and requests only its rejected-row workbook',()=>{
  TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting()]});const service=TestBed.inject(ShipmentExcel),http=TestBed.inject(HttpTestingController);
  for(let i=0;i<2;i++){service.save('assignment','same-plan').subscribe();const request=http.expectOne('/api/v1/shipment-excel/assignment/import');expect(request.request.body).toEqual({token:'same-plan'});request.flush({rows:[],errorsToken:'errors'});}
  service.errors('assignment','errors').subscribe();const errors=http.expectOne('/api/v1/shipment-excel/assignment/errors');expect(errors.request.responseType).toBe('blob');expect(errors.request.body).toEqual({token:'errors'});errors.flush(new Blob());http.verify();
 });
});
