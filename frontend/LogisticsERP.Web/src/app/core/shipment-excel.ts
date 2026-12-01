import {Injectable,inject} from '@angular/core';
import {HttpClient,HttpParams} from '@angular/common/http';
export type ShipmentExcelKind='creation'|'receiving'|'sorting'|'assignment';
export interface ShipmentExcelPreview{token:string;rows:{input:{row:number;values:Record<string,string>};status:string;message:string|null;fee:number|null;shipmentId:number|null;trackingNo:string|null}[];}
export interface ShipmentExcelOutcome{rows:{row:number;status:string;message:string|null;id:number|null;trackingNo:string|null}[];errorsToken:string|null;}
@Injectable({providedIn:'root'})
export class ShipmentExcel {
 private http=inject(HttpClient);
 private url(kind:ShipmentExcelKind){return '/api/v1/shipment-excel/'+kind;}
 template(kind:ShipmentExcelKind,empty:boolean,filters:Record<string,number>){let params=new HttpParams().set('empty',empty);for(const[key,value]of Object.entries(filters))if(value>0)params=params.set(key,value);return this.http.get(this.url(kind)+'/template',{params,responseType:'blob'});}
 verify(kind:ShipmentExcelKind,file:File){const form=new FormData();form.append('file',file);return this.http.post<ShipmentExcelPreview>(this.url(kind)+'/verify',form);}
 save(kind:ShipmentExcelKind,token:string){return this.http.post<ShipmentExcelOutcome>(this.url(kind)+'/import',{token});}
 errors(kind:ShipmentExcelKind,token:string){return this.http.post(this.url(kind)+'/errors',{token},{responseType:'blob'});}
}
