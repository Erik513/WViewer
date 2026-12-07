using System;
using System.IO;
using System.Linq;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class SiteOrderTests
    {
        [Fact]
        public void SitesKeepTheOrderTheyWereGiven()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
            try
            {
                var service = new StreamSiteService(new XmlStreamSiteRepository(path), new UrlValidator());
                Assert.True(service.SaveSite(new StreamSite("Aaa", "https://aaa.example/"), "", out _));
                Assert.Equal(new[] { "Twitch", "YouTube", "Aaa" }, service.LoadSites().Select(site => site.Name));

                Assert.True(service.MoveSite("https://aaa.example/", -2));
                Assert.Equal(new[] { "Aaa", "Twitch", "YouTube" }, service.LoadSites().Select(site => site.Name));

                Assert.False(service.MoveSite("https://aaa.example/", -1));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
