using System;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaScout.Helpers;

namespace MediaScout.GUITypes
{
    /// <summary>
    /// What movies, TV shows and episodes have in common as far as their metadata files go: whether metadata was found for
    /// them, whether it has been edited since it was loaded, and reading a metadata file into them.
    /// </summary>
    public abstract class MetadataItem : ObservableObject
    {
        /// <summary>True once a metadata file (XML or NFO) has been read for this item.</summary>
        public bool HasMetadata
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(HasMetadata));
            }
        }

        /// <summary>True when the item has been edited since its metadata was loaded or saved, so there is something to save.</summary>
        public bool MetadataChanged
        {
            get;
            set
            {
                field = value;
                OnPropertyChanged(nameof(MetadataChanged));
            }
        }

        // Every edit made through an item's properties lands in both metadata formats, so the item now has something to save.
        protected void MarkChanged() => MetadataChanged = true;

        /// <summary>
        /// Reads a metadata file and hands it to <paramref name="adopt"/>, which copies it into the item. Returns whether that
        /// worked; a file that is missing, unreadable or cannot be applied leaves <see cref="HasMetadata"/> as it was.
        /// </summary>
        protected bool LoadMetadataFile<T>(string? path, Action<T> adopt) where T : class =>
            MetadataFileHelper.TryLoad<T>(path, loaded =>
            {
                adopt(loaded);
                HasMetadata = true;
            });
    }
}
