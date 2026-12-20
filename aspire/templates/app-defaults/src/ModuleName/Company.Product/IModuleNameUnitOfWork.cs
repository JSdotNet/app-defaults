using Company.Product.Core;

namespace Company.Product;

/// <summary>
/// The module's own unit of work, so a host with several modules resolves the right one and a test
/// substitutes it; implemented in Storage/ (ADR 0005).
/// </summary>
public interface IModuleNameUnitOfWork : IUnitOfWork;
