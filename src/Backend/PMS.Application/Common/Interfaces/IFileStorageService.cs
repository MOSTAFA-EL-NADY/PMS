namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Binary storage for uploaded media. Implementations return a ROOT-RELATIVE url
/// (e.g. "/uploads/products/{tenant}/{guid}.jpg") — never an absolute one, so stored
/// rows survive a host or domain change.
/// </summary>
public interface IFileStorageService
{
    /// <param name="folder">Logical bucket, e.g. "products". Tenant scoping is applied by the implementation.</param>
    /// <returns>The root-relative URL to persist and serve.</returns>
    Task<string> SaveAsync(Stream content, string fileName, string folder, CancellationToken ct = default);

    /// <summary>Removes a file by its stored root-relative URL. A missing file is not an error.</summary>
    Task DeleteAsync(string url, CancellationToken ct = default);
}
