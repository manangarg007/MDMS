using MDMS.Application.DTOs;
using MDMS.Domain.Configuration;
using MDMS.Domain.Entities;
using System.Text.Json;

namespace MDMS.Application.UseCases.Bills;

public sealed class ProgressiveTariff
{
    private readonly BillingTariffOptions _options;

    public ProgressiveTariff(BillingTariffOptions options)
    {
        var tariff = options.Progressive;
        if (tariff.FirstSlabLimit <= 0m || tariff.SecondSlabLimit <= tariff.FirstSlabLimit ||
            tariff.FirstSlabRate <= 0m || tariff.SecondSlabRate <= 0m || tariff.ThirdSlabRate <= 0m ||
            tariff.FixedCharge < 0m || tariff.TaxRate < 0m)
        {
            throw new InvalidOperationException("Billing:Progressive must define valid slab limits, rates, fixed charge, and tax.");
        }

        _options = options;
    }

    public BillTariffBreakdownDto Calculate(decimal consumption)
    {
        var tariff = _options.Progressive;
        BillTariffSlabDto[] slabs =
        [
            CreateSlab(consumption, 0m, tariff.FirstSlabLimit, tariff.FirstSlabRate),
            CreateSlab(consumption, tariff.FirstSlabLimit, tariff.SecondSlabLimit, tariff.SecondSlabRate),
            CreateSlab(consumption, tariff.SecondSlabLimit, null, tariff.ThirdSlabRate)
        ];
        var energy = slabs.Sum(slab => slab.Amount);
        var tax = (energy + tariff.FixedCharge) * tariff.TaxRate;
        return new(_options.Currency, slabs, energy, tariff.FixedCharge, tariff.TaxRate, tax);
    }

    public BillTariffBreakdownDto ApplyTo(Bill bill)
    {
        var breakdown = Calculate(bill.Units);
        bill.Amount = RoundMoney(breakdown.EnergyCharge + breakdown.FixedCharge + breakdown.TaxAmount);
        bill.DueDate = _options.GetDueDate(bill.GeneratedDate);
        bill.TariffBreakdownJson = JsonSerializer.Serialize(breakdown);
        return breakdown;
    }

    public decimal DailyEnergyCharge(decimal before, decimal after) =>
        RoundMoney(Calculate(after).EnergyCharge) - RoundMoney(Calculate(before).EnergyCharge);

    private static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static BillTariffSlabDto CreateSlab(decimal consumption, decimal from, decimal? to, decimal rate)
    {
        var units = Math.Max(0m, Math.Min(consumption, to ?? consumption) - from);
        return new(from, to, units, rate, units * rate);
    }
}
