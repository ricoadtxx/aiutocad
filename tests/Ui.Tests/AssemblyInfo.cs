// WPF's XAML parser is not safe when several STA threads load views at once (random "key ... not present" parse errors).
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
[assembly: AssemblyFixture(typeof(Aiutocad.Ui.Tests.TestTemp))]
