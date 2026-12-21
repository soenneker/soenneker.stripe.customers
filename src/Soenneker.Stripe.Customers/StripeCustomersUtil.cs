using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Kiota.Abstractions;
using Soenneker.Stripe.Client;
using Soenneker.Stripe.Client.Abstract;
using Soenneker.Stripe.OpenApiClient.Models;
using Soenneker.Stripe.OpenApiClient.V1.Customers;
using Soenneker.Stripe.Customers.Abstract;

namespace Soenneker.Stripe.Customers;

public sealed class StripeCustomersUtil(IStripeClientUtil client) : IStripeCustomersUtil
{
    private static readonly string[] _customerFields =
        ["email", "name", "description", "metadata", "phone", "invoice_prefix", "preferred_locales", "tax_exempt", "address", "shipping"];
    private static readonly string[] _taxFields = ["ip_address"];
    private static readonly string[] _invoiceFields = ["custom_fields", "footer", "rendering_options"];

    public async ValueTask<Customer?> Create(string email, string name, string userId, CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        var options = new PostCustomersXWwwFormUrlencodedRequest { Email = email, Name = name };
        options.Metadata = new() { PostCustomersXWwwFormUrlencodedRequestMetadataAnyOf1 = new() { AdditionalData = { ["userId"] = userId } } };
        return await api.V1.Customers.PostAsync(options, cancellationToken: cancellationToken);
    }

    public async ValueTask<List<Customer>?> GetAll(CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        List<Customer>? result = null;
        var endpoint = api.V1.Customers;
        string? cursor = null;
        Action<RequestConfiguration<CustomersRequestBuilder.CustomersRequestBuilderGetQueryParameters>> configurePage = c =>
        {
            c.QueryParameters.Limit = 100;
            c.QueryParameters.StartingAfter = cursor;
        };

        do
        {
            var page = await endpoint.GetAsync(configurePage, cancellationToken);
            if (page?.Data is not { Count: > 0 }) break;
            if (result == null) result = page.Data;
            else result.AddRange(page.Data);
            cursor = page.HasMore == true ? page.Data[^1].Id : null;
        } while (cursor != null);
        return result ?? [];
    }

    public async ValueTask<Customer?> Get(string id, CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        return (await api.V1.Customers[id].GetAsync(cancellationToken: cancellationToken))?.Customer;
    }

    public async ValueTask<Customer?> GetByUserId(string userId, CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        var page = await api.V1.Customers.Search.GetAsync(c => { c.QueryParameters.Limit = 1; c.QueryParameters.Query = $"metadata[\"userId\"]:\"{userId}\""; }, cancellationToken);
        return page?.Data is { Count: > 0 } data ? data[0] : null;
    }

    public async ValueTask Delete(string id, string email, CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        await api.V1.Customers[id].DeleteAsync(new(), cancellationToken: cancellationToken);
    }

    public async ValueTask DeleteAll(CancellationToken cancellationToken = default)
    {
        foreach (var customer in await GetAll(cancellationToken) ?? [])
            await Delete(customer.Id!, customer.Email ?? "", cancellationToken);
    }

    public async ValueTask DeleteByUserId(string userId, CancellationToken cancellationToken = default)
    {
        var customer = await GetByUserId(userId, cancellationToken);
        if (customer?.Id is not null) await Delete(customer.Id, customer.Email ?? "", cancellationToken);
    }

    public async ValueTask<Customer?> Update(Customer customer, CancellationToken cancellationToken = default)
    {
        var options = StripeModelUtil.SelectFields(customer, PostCustomersCustomerXWwwFormUrlencodedRequest.CreateFromDiscriminatorValue,
            _customerFields);
        if (customer.Tax != null)
            options.Tax = StripeModelUtil.SelectFields(customer.Tax,
                PostCustomersCustomerXWwwFormUrlencodedRequestTax.CreateFromDiscriminatorValue, _taxFields);
        if (customer.InvoiceSettings != null)
        {
            options.InvoiceSettings = StripeModelUtil.SelectFields(customer.InvoiceSettings,
                PostCustomersCustomerXWwwFormUrlencodedRequestInvoiceSettings.CreateFromDiscriminatorValue,
                _invoiceFields);
            options.InvoiceSettings.DefaultPaymentMethod = GetPaymentMethodId(customer.InvoiceSettings.DefaultPaymentMethod);
        }
        var api = await client.Get(cancellationToken);
        return await api.V1.Customers[customer.Id!].PostAsync(options, cancellationToken: cancellationToken);
    }

    public async ValueTask<string?> GetDefaultPaymentMethodId(string id, CancellationToken cancellationToken = default) =>
        GetPaymentMethodId((await Get(id, cancellationToken))?.InvoiceSettings?.DefaultPaymentMethod);

    private static string? GetPaymentMethodId(InvoiceSettingCustomerSettingDefaultPaymentMethod? value)
    {
        if (value is null)
            return null;
        if (value.AdditionalData is { Count: 0 })
        {
            if (value.PaymentMethod is null && value.String is not null)
                return value.String;
            if (value.String is null && value.PaymentMethod is { AdditionalData.Count: 0 } method)
                return method.Id;
        }

        // Keep the generated serializer's behavior for unknown or ambiguous union values.
        return value.GetId();
    }

    public async ValueTask UpdateDefaultPaymentMethod(string id, string paymentMethodId, CancellationToken cancellationToken = default)
    {
        var api = await client.Get(cancellationToken);
        var options = new PostCustomersCustomerXWwwFormUrlencodedRequest { InvoiceSettings = new() };
        options.InvoiceSettings.DefaultPaymentMethod = paymentMethodId;
        await api.V1.Customers[id].PostAsync(options, cancellationToken: cancellationToken);
    }

    public ValueTask DeleteDefaultPaymentMethod(string id, CancellationToken cancellationToken = default) => UpdateDefaultPaymentMethod(id, "", cancellationToken);
    public void Dispose() { }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
