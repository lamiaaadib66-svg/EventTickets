using System.ComponentModel.DataAnnotations;
using EventTickets.Core.Models;
using EventTickets.Core.Services;

namespace EventTickets.Web.Models;

public class RegisterVm
{
    [Required(ErrorMessage = "Le prénom est obligatoire"), Display(Name = "Prénom")] public string FirstName { get; set; } = "";
    [Required(ErrorMessage = "Le nom est obligatoire"), Display(Name = "Nom")] public string LastName { get; set; } = "";
    [Required(ErrorMessage = "L'e-mail est obligatoire"), EmailAddress(ErrorMessage = "E-mail invalide"), Display(Name = "E-mail")] public string Email { get; set; } = "";
    [Display(Name = "Téléphone")] public string Phone { get; set; } = "";
    [Required(ErrorMessage = "Le mot de passe est obligatoire"), MinLength(6, ErrorMessage = "6 caractères minimum"), DataType(DataType.Password), Display(Name = "Mot de passe")] public string Password { get; set; } = "";
    [Compare(nameof(Password), ErrorMessage = "Les mots de passe ne correspondent pas"), DataType(DataType.Password), Display(Name = "Confirmation")] public string ConfirmPassword { get; set; } = "";
}

public class LoginVm
{
    [Required(ErrorMessage = "L'e-mail est obligatoire"), EmailAddress, Display(Name = "E-mail")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Le mot de passe est obligatoire"), DataType(DataType.Password), Display(Name = "Mot de passe")] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class ProfileVm
{
    [Required, Display(Name = "Prénom")] public string FirstName { get; set; } = "";
    [Required, Display(Name = "Nom")] public string LastName { get; set; } = "";
    [Display(Name = "Téléphone")] public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
}

public class EventSearchVm
{
    public string? Q { get; set; }
    public string? Type { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public decimal? MaxPrice { get; set; }
    public string Sort { get; set; } = "date";
    public int Page { get; set; } = 1;
    public PagedResult<Event> Result { get; set; } = new();
    public List<string> Types { get; set; } = new();
}
