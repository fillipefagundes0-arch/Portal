using System.ComponentModel.DataAnnotations;
using InstrumentPortal.Domain;

internal static class FirstRun {
 public static string ReadAdminPassword() {
  if(Console.IsInputRedirected)throw new InvalidOperationException("Primeiro acesso: inicie o Portal.exe de forma interativa para definir a senha do administrador, ou configure Bootstrap:Password.");
  Console.WriteLine("Primeira execução: crie a senha do usuário admin. Ela não será salva em texto simples.");
  while(true) {
   Console.Write("Nova senha (12 a 128 caracteres, letras e números): ");var password=ReadSecret();
   Console.Write("Confirme a senha: ");var confirmation=ReadSecret();
   if(password!=confirmation){Console.WriteLine("As senhas não coincidem.");continue;}
   try{EngineeringRules.Password(password);return password;}
   catch(ValidationException error){Console.WriteLine(error.Message);}
  }
 }
 static string ReadSecret() {
  var value=new System.Text.StringBuilder();
  while(true) {
   var key=Console.ReadKey(intercept:true);
   if(key.Key==ConsoleKey.Enter){Console.WriteLine();return value.ToString();}
   if(key.Key==ConsoleKey.Backspace){if(value.Length>0)value.Length--;}
   else if(!char.IsControl(key.KeyChar))value.Append(key.KeyChar);
  }
 }
}
