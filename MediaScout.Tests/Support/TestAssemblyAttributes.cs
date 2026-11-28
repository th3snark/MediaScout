using Xunit;

// WPF is not safe to drive from several test threads at once: concurrent first loads of the theme
// dictionaries race inside the framework. One collection per assembly keeps tests serial; WpfFact still gives each test a UI thread.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
