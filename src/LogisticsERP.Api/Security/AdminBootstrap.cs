using LogisticsERP.Application.Security;
namespace LogisticsERP.Api.Security;
public static class AdminBootstrap {
 public static async Task RunAsync(IServiceProvider services){
  Console.Write("Existing AppUser UserID for bootstrap: ");if(!long.TryParse(Console.ReadLine(),out var id)||id<=0)throw new InvalidOperationException("Invalid UserID");
  Console.Write("New administrator password (hidden): ");var chars=new List<char>();ConsoleKeyInfo key;
  while((key=Console.ReadKey(true)).Key!=ConsoleKey.Enter){if(key.Key==ConsoleKey.Backspace){if(chars.Count>0)chars.RemoveAt(chars.Count-1);}else if(!char.IsControl(key.KeyChar))chars.Add(key.KeyChar);}
  Console.WriteLine();using var scope=services.CreateScope();await scope.ServiceProvider.GetRequiredService<SecurityService>().BootstrapAdministratorAsync(id,new string(chars.ToArray()),default);Console.WriteLine("Administrator credential initialized for existing AppUser.");
 }
}

