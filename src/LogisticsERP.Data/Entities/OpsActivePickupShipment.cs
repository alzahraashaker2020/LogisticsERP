using Microsoft.EntityFrameworkCore;namespace LogisticsERP.Data.Entities;
[Keyless] public sealed class OpsActivePickupShipment{public long CompanyID{get;set;}public long ShipmentID{get;set;}public string PartyType{get;set;}="";public long PartyID{get;set;}}
