using System.ComponentModel.DataAnnotations;

namespace TradeLiga.Models;

public class RegisterInput
{
    public const string NicknamePattern = "[A-Za-z0-9_]{3,24}";

    [Required(ErrorMessage = "Укажите ник")]
    [RegularExpression(NicknamePattern, ErrorMessage = "Используйте 3–24 символа из A–Z, a–z, цифр и подчёркивания.")]
    public string Nickname { get; set; } = string.Empty;
    [Required(ErrorMessage = "Укажите электронную почту")]
    [EmailAddress(ErrorMessage = "Укажите корректную электронную почту")]
    [StringLength(256, ErrorMessage = "Адрес почты не должен превышать 256 символов")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите пароль")]
    [MinLength(8, ErrorMessage = "Пароль должен содержать минимум 8 символов")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторите пароль")]
    [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginInput
{
    [Required(ErrorMessage = "Укажите электронную почту")]
    [EmailAddress(ErrorMessage = "Укажите корректную электронную почту")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите пароль")]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class ForgotPasswordInput
{
    [Required(ErrorMessage = "Введите электронную почту."), EmailAddress(ErrorMessage = "Проверьте адрес."), StringLength(256)]
    public string Email { get; set; } = "";
}

public class ResetPasswordInput
{
    [Required(ErrorMessage = "Введите код из письма."), RegularExpression("[0-9]{6}", ErrorMessage = "Код состоит из шести цифр.")]
    public string Code { get; set; } = "";
    [Required, MinLength(8, ErrorMessage = "Пароль должен содержать минимум 8 символов.")]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password), ErrorMessage = "Пароли не совпадают.")]
    public string ConfirmPassword { get; set; } = "";
}
