namespace ClaimsModule.Application.Abstractions;

// Writes go to the configured provider; reads go to the provider a document was written to, so switching
// Storage:Provider does not orphan documents stored earlier.
public interface IStorageServiceResolver
{
    // The provider new files are written to (Storage:Provider). Throws if it is not configured.
    IStorageService Current { get; }

    // The storage a document was written to, or null when that provider is unknown or not configured here.
    IStorageService? For(string provider);
}
