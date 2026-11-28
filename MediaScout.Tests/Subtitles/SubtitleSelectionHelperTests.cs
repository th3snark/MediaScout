using System.Collections.Generic;
using MediaScout.Enums;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles.Model;
using Xunit;

namespace MediaScout.Tests
{
    public class SubtitleSelectionHelperTests
    {
        private static Subtitle Candidate(
           string language = "en",
           bool machineTranslated = false,
           bool aiTranslated = false,
           bool fromTrusted = false,
           bool hd = false,
           int downloadCount = 0,
           bool foreignPartsOnly = false,
           bool hearingImpaired = false,
           long fileId = 1) =>
           new()
           {
               Attributes = new SubtitleAttributes
               {
                   Language = language,
                   MachineTranslated = machineTranslated,
                   AiTranslated = aiTranslated,
                   FromTrusted = fromTrusted,
                   Hd = hd,
                   DownloadCount = downloadCount,
                   ForeignPartsOnly = foreignPartsOnly,
                   HearingImpaired = hearingImpaired,
                   Files = [new SubtitleFile { FileId = fileId, FileName = "sub.srt" }],
               },
           };

        [Fact]
        public void SelectBestMatch_Empty_ReturnsNull()
        {
            Assert.Null(SubtitleSelectionHelper.SelectBestMatch([], SubtitleVariant.Full, excludeMachineTranslated: true));
        }

        [Fact]
        public void SelectBestMatch_NoFiles_IsExcluded()
        {
            var noFiles = new Subtitle { Attributes = new SubtitleAttributes { Language = "en", Files = [] } };

            var result = SubtitleSelectionHelper.SelectBestMatch([noFiles], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Null(result);
        }

        [Fact]
        public void SelectBestMatch_Full_ExcludesForcedAndHearingImpairedResults()
        {
            var forced = Candidate(foreignPartsOnly: true, fileId: 1);
            var sdh = Candidate(hearingImpaired: true, fileId: 2);
            var full = Candidate(fileId: 3);

            var result = SubtitleSelectionHelper.SelectBestMatch([forced, sdh, full], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Equal(3, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_Forced_OnlyConsidersForeignPartsOnlyResults()
        {
            var full = Candidate(fileId: 1);
            var forced = Candidate(foreignPartsOnly: true, fileId: 2);

            var result = SubtitleSelectionHelper.SelectBestMatch([full, forced], SubtitleVariant.Forced, excludeMachineTranslated: true);

            Assert.Equal(2, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_Sdh_OnlyConsidersHearingImpairedResults()
        {
            var full = Candidate(fileId: 1);
            var sdh = Candidate(hearingImpaired: true, fileId: 2);

            var result = SubtitleSelectionHelper.SelectBestMatch([full, sdh], SubtitleVariant.Sdh, excludeMachineTranslated: true);

            Assert.Equal(2, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_ExcludeMachineTranslated_FiltersOutMachineAndAiTranslated()
        {
            var machine = Candidate(machineTranslated: true, fileId: 1);
            var ai = Candidate(aiTranslated: true, fileId: 2);
            var human = Candidate(fileId: 3);

            var result = SubtitleSelectionHelper.SelectBestMatch([machine, ai, human], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Equal(3, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_ExcludeMachineTranslatedFalse_MachineTranslatedStillEligible()
        {
            var machine = Candidate(machineTranslated: true, downloadCount: 100, fileId: 1);

            var result = SubtitleSelectionHelper.SelectBestMatch([machine], SubtitleVariant.Full, excludeMachineTranslated: false);

            Assert.Equal(1, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_PrefersTrustedOverUntrusted()
        {
            var untrusted = Candidate(downloadCount: 1000, fileId: 1);
            var trusted = Candidate(fromTrusted: true, downloadCount: 1, fileId: 2);

            var result = SubtitleSelectionHelper.SelectBestMatch([untrusted, trusted], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Equal(2, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_TrustedTie_PrefersHd()
        {
            var sd = Candidate(fromTrusted: true, hd: false, downloadCount: 1000, fileId: 1);
            var hd = Candidate(fromTrusted: true, hd: true, downloadCount: 1, fileId: 2);

            var result = SubtitleSelectionHelper.SelectBestMatch([sd, hd], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Equal(2, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_TrustedAndHdTie_PrefersHigherDownloadCount()
        {
            var lower = Candidate(fromTrusted: true, hd: true, downloadCount: 10, fileId: 1);
            var higher = Candidate(fromTrusted: true, hd: true, downloadCount: 20, fileId: 2);

            var result = SubtitleSelectionHelper.SelectBestMatch([lower, higher], SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.Equal(2, result!.Attributes!.Files![0].FileId);
        }

        [Fact]
        public void SelectBestMatch_IgnoresOtherLanguages_CallerIsResponsibleForPreFiltering()
        {
            // SelectBestMatch itself doesn't filter by language - callers pre-filter to one language's
            // candidates before calling it (search results mix languages together).
            List<Subtitle> mixed = [Candidate(language: "en", fileId: 1), Candidate(language: "fr", fileId: 2)];

            var result = SubtitleSelectionHelper.SelectBestMatch(mixed, SubtitleVariant.Full, excludeMachineTranslated: true);

            Assert.NotNull(result);
        }
    }
}
