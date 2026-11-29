using ClaimsModule.Domain.Documents;
using FluentValidation;

namespace ClaimsModule.Application.Documents.Commands.UploadClaimDocument;

public sealed class UploadClaimDocumentCommandValidator : AbstractValidator<UploadClaimDocumentCommand>
{
    public UploadClaimDocumentCommandValidator()
    {
        RuleFor(c => c.DocumentType).IsInEnum();
        RuleFor(c => c.FileName).NotEmpty().OverridePropertyName("File");
        RuleFor(c => c.ContentType)
            .Must(type => DocumentRules.AllowedContentTypes.Contains(type ?? string.Empty))
            .WithMessage("File type is not allowed. Allowed types: PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV.")
            .OverridePropertyName("File");
        RuleFor(c => c.FileSizeBytes)
            .InclusiveBetween(1, DocumentRules.MaxFileSizeBytes)
            .WithMessage("File must not be empty and must not exceed 50 MB.")
            .OverridePropertyName("File");
        RuleFor(c => c.Notes).MaximumLength(DocumentRules.MaxNotesLength);
    }
}
