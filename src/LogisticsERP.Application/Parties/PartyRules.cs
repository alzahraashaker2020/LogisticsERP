using System.Net.Mail;
namespace LogisticsERP.Application.Parties;
public static class PartyRules {
 static bool Text(string? text,int max)=>!string.IsNullOrWhiteSpace(text)&&text.Trim().Length<=max;
 static bool Length(string? text,int max)=>(text?.Length??0)<=max;
 public static bool IsValid(PartyKind kind,PartyRequest r)=>Text(r.Code,30)&&Text(r.Name,200)&&Length(r.Mobile,30)&&Length(r.Email,254)&&Length(r.Address,500)&&Length(r.NationalId,30)&&Length(r.CommercialRegistrationNo,50)&&Length(r.TaxNo,50)&&(string.IsNullOrEmpty(r.Email)||(MailAddress.TryCreate(r.Email,out var email)&&email.Address.Equals(r.Email,StringComparison.OrdinalIgnoreCase)))&&(kind==PartyKind.Merchant?r.BranchId is null&&r.NationalId is null&&r.CommercialRegistrationNo is null&&r.TaxNo is null:kind==PartyKind.Courier?r.BranchId is >0&&r.Email is null&&r.Address is null&&r.CommercialRegistrationNo is null&&r.TaxNo is null:r.BranchId is null&&r.Address is null&&r.NationalId is null);
}

