using Emerald.CoreX.Models;
using Microsoft.UI.Xaml.Data;
using System;

namespace Emerald.Helpers.Converters;

public class AccountTypeToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is AccountType accountType)
        {
            return accountType switch
            {
                AccountType.Microsoft => "\uEC05", // Microsoft icon
                AccountType.Offline => "\uF384",   // Person icon
                _ => "\uE77B"                       // Account icon
            };
        }
        return "\uE77B";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}
