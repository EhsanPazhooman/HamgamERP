using System;
using Hamgam.Product.Contracts;

namespace Hamgam.Product.Domain;

// Random technical identity; collision is still arbitrated by the store.
public sealed class ProductIdGenerator : IProductIdGenerator
{
    public ProductId NewId() => new(Guid.NewGuid().ToString("N"));
}
