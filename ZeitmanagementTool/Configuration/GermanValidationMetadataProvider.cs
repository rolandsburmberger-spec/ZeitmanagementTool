using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ZeitmanagementTool.Configuration
{
    // Sorgt dafür, dass Validierungsmeldungen ohne explizite ErrorMessage nicht auf die
    // englischen Framework-Standardtexte zurückfallen ("The X field is required.").
    // Betrifft auch das implizite Required, das MVC für non-nullable Referenztypen erzeugt.
    public class GermanValidationMetadataProvider : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var metadata in context.ValidationMetadata.ValidatorMetadata)
            {
                if (metadata is not ValidationAttribute attribute || !string.IsNullOrEmpty(attribute.ErrorMessage))
                {
                    continue;
                }

                attribute.ErrorMessage = attribute switch
                {
                    RequiredAttribute => "Das Feld '{0}' ist erforderlich.",
                    StringLengthAttribute => "Das Feld '{0}' darf maximal {1} Zeichen lang sein.",
                    MaxLengthAttribute => "Das Feld '{0}' darf maximal {1} Zeichen lang sein.",
                    MinLengthAttribute => "Das Feld '{0}' muss mindestens {1} Zeichen lang sein.",
                    RangeAttribute => "Das Feld '{0}' muss zwischen {1} und {2} liegen.",
                    EmailAddressAttribute => "Bitte geben Sie eine gültige E-Mail-Adresse ein.",
                    CompareAttribute => "Die Felder '{0}' und '{1}' stimmen nicht überein.",
                    RegularExpressionAttribute => "Das Feld '{0}' hat kein gültiges Format.",
                    _ => attribute.ErrorMessage
                };
            }

            // MVC markiert non-nullable Referenztypen als Pflichtfelder, erzeugt das RequiredAttribute
            // aber erst später mit englischem Standardtext. Hier vorab mit deutschem Text ergänzen.
            if (context.ValidationMetadata.IsRequired == true
                && !context.ValidationMetadata.ValidatorMetadata.OfType<RequiredAttribute>().Any())
            {
                context.ValidationMetadata.ValidatorMetadata.Add(
                    new RequiredAttribute { ErrorMessage = "Das Feld '{0}' ist erforderlich." });
            }
        }
    }
}
