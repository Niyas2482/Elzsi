namespace Elzsi.Api.Helpers;

public static class PasswordPolicy
{
    public static bool IsValid(string? password, out string error)
    {
        error = "";
        if (string.IsNullOrEmpty(password) || password.Length < 10)
            error = "Password must be at least 10 characters.";
        else if (password.Length > 128)
            error = "Password must be at most 128 characters.";
        else if (!password.Any(char.IsUpper))
            error = "Password must contain an upper-case letter.";
        else if (!password.Any(char.IsLower))
            error = "Password must contain a lower-case letter.";
        else if (!password.Any(char.IsDigit))
            error = "Password must contain a digit.";
        else if (password.All(char.IsLetterOrDigit))
            error = "Password must contain a symbol.";

        return error == "";
    }
}