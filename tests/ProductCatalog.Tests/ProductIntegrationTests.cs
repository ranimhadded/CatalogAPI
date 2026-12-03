
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProductCatalog.Api.Data;
using ProductCatalog.Api.Models;
using Xunit;

namespace ProductCatalog.Tests;

public class ProductIntegrationTests
{
    [Fact]
    public async Task CreateProduct_SavesProductInSqlServer()
    {
        var connectionString =
            Environment.GetEnvironmentVariable("CATALOG_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "CATALOG_TEST_CONNECTION environment variable is missing.");

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<
                        IDbContextOptionsConfiguration<AppDbContext>>();

                    services.AddDbContext<AppDbContext>(options =>
                    {
                        options.UseSqlServer(connectionString);
                    });
                });
            });

        // Create the test database if it does not exist.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            await db.Database.EnsureCreatedAsync();
        }

        var client = factory.CreateClient();

        var productName = "IT-" + Guid.NewGuid().ToString("N")[..6];

        var newProduct = new Product
        {
            Name = productName,
            Price = 199.99m
        };

        // Send a POST request to the real API endpoint.
        var response = await client.PostAsJsonAsync(
            "/api/create-product",
            newProduct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var createdProduct =
            await response.Content.ReadFromJsonAsync<Product>();

        Assert.NotNull(createdProduct);

        // Verify that the product was actually saved in SQL Server.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var savedProduct = await db.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Name == productName);

            Assert.NotNull(savedProduct);
            Assert.Equal(199.99m, savedProduct.Price);
        }
    }
}
