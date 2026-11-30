using System;
using System.Collections.Generic;
using System.Linq;
using DeepSpaceAE.Core.Network;
using Xunit;
namespace DeepSpaceAE.Tests;
public sealed class AcquisitionTests
{
    [Fact]
    public void StockCatalogExcludesTheReceiverAndKeepsNonzeroAppearanceChances()
    {
        Assert.Equal(19,AcquisitionCatalog.Offers.Count);
        Assert.Equal(19,AcquisitionCatalog.Offers.Select(o=>o.Id).Distinct().Count());
        Assert.DoesNotContain(AcquisitionCatalog.Offers,o=>o.Id=="deepspaceae.energy_receiver");
        Assert.DoesNotContain(AcquisitionCatalog.Offers,o=>o.Id=="deepspaceae.fluid_interface");
        Assert.Equal(350,AcquisitionCatalog.Price("deepspaceae.energy_receiver"));
        foreach(var offer in AcquisitionCatalog.Offers)
        {
            Assert.InRange(offer.FirstChance,1,100);
            Assert.InRange(offer.BulkChance,1,offer.FirstChance-1);
            Assert.True(offer.Price>0 && offer.FirstQuantity>0);
            Assert.InRange(offer.BulkMinimum,offer.FirstQuantity+1,offer.BulkMaximum);
        }
        Assert.All(AcquisitionCatalog.Starter,id=>Assert.Contains(AcquisitionCatalog.Offers,o=>o.Id==id));
    }
    [Theory]
    [InlineData(true,true)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void BothPassesRollEveryOfferIndependently(bool first,bool bulk)
    {
        var offers=AcquisitionCatalog.Offers;
        var chances=new List<int>();
        var rolled=AcquisitionCatalog.RollStock(p=>{
            chances.Add(p);
            return chances.Count<=offers.Count ? first : bulk;
        },(_,max)=>max);
        Assert.Equal(offers.Select(o=>o.FirstChance).Concat(offers.Select(o=>o.BulkChance)),chances);
        var expected=offers.SelectMany(o=>Enumerable.Repeat(o.Id,first?o.FirstQuantity:0))
            .Concat(offers.SelectMany(o=>Enumerable.Repeat(o.Id,bulk?o.BulkMaximum:0)));
        Assert.Equal(expected,rolled);
        Assert.Equal(rolled.ToArray(),AcquisitionCatalog.PairWirelessStock(rolled).ToArray());
    }
    [Fact]
    public void StarterKitAndUpgradeCostMatchTheAgreedBaseline()
    {
        Assert.Equal(200,AcquisitionCatalog.EngineerCost); Assert.Equal(18,AcquisitionCatalog.Starter.Count);
        Assert.Equal(8,AcquisitionCatalog.Starter.Count(id=>id=="deepspaceae.pipeline"));
        Assert.Equal(2,AcquisitionCatalog.Starter.Count(id=>id=="deepspaceae.disk_small"));
        Assert.Single(AcquisitionCatalog.Starter,id=>id=="deepspaceae.core");
        Assert.DoesNotContain("deepspaceae.disk_large",AcquisitionCatalog.Starter);
    }
    [Fact]
    public void SavedOrdersKeepTheirOrderAndOfferOnlyWholeWirelessPairs()
    {
        var wireless=AcquisitionCatalog.Wireless;
        var old=new[]{wireless,"core",wireless,wireless};
        Assert.Equal(new[]{"core",wireless,wireless},AcquisitionCatalog.PairWirelessStock(old));
        var current=new[]{"core",wireless,wireless,"drawer",wireless,wireless,wireless,wireless};
        Assert.Equal(current,AcquisitionCatalog.PairWirelessStock(current));
        var guaranteed=AcquisitionCatalog.RollStock(p=>p==100,(min,_)=>min);
        Assert.Equal(2,guaranteed.Count(id=>id=="deepspaceae.disk_small"));
        Assert.Single(guaranteed,id=>id=="deepspaceae.disk_large");
        Assert.Single(guaranteed,id=>id=="deepspaceae.tag_upgrade");
        Assert.Throws<InvalidOperationException>(()=>AcquisitionCatalog.RollStock(_=>true,(_,max)=>max+1));
    }
}
