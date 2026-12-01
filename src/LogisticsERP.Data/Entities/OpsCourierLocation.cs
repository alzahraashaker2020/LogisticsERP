namespace LogisticsERP.Data.Entities;
public sealed class OpsCourierLocation {public Guid SessionID{get;set;}public long UserID{get;set;}public long CompanyID{get;set;}public long CourierID{get;set;}public double Latitude{get;set;}public double Longitude{get;set;}public double Accuracy{get;set;}public DateTime CapturedAt{get;set;}public bool IsSharing{get;set;}public byte[] RowVersion{get;set;}=[];}

