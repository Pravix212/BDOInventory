using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace BDOInventory;

public class BDOInventoryWindow : Window, IDisposable
{
    private readonly Configuration _config;
    private string _selectedCategory = "All";
    private readonly List<string> _searchHistory = new();

    private readonly string[] _categories = { "All", "Weapons", "Armor", "Consumables", "Materials", "Misc" };

    // Sorting
    private int _sortColumn = 0;        // 0 = Item, 1 = Location, 2 = Source
    private bool _sortAscending = true;

    public BDOInventoryWindow(Configuration config) : base("BDOInventory")
    {
        _config = config;

        Position = config.WindowPosition ?? new Vector2(100, 100);
        Size = config.WindowSize ?? new Vector2(1100, 750);
        searchText = config.LastSearch;
        searchUnowned = config.SearchUnowned;
    }

    public override void Draw()
    {
        if (ImGui.IsKeyPressed(ImGuiKey.F) && ImGui.GetIO().KeyCtrl)
            IsOpen = !IsOpen;

        if (!IsOpen) return;

        bool isOpen = IsOpen;
        if (ImGui.Begin("BDOInventory - Global Item Search", ref isOpen))
        {
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 160);
            ImGui.InputTextWithHint("##search", "Type item name... (Ctrl+F to focus)", ref searchText, 256);

            ImGui.SameLine();
            if (ImGui.Button("Search"))
            {
                AddToHistory(searchText);
                PerformSearch();
            }

            ImGui.SameLine();
            ImGui.Checkbox("Include items I don't own", ref searchUnowned);

            if (_searchHistory.Count > 0)
            {
                ImGui.Separator();
                ImGui.Text("Recent:");
                ImGui.SameLine();
                foreach (var term in _searchHistory.Take(5))
                {
                    if (ImGui.SmallButton(term)) { searchText = term; PerformSearch(); }
                    ImGui.SameLine();
                }
            }

            ImGui.Separator();

            ImGui.Text("Filter:");
            ImGui.SameLine();
            foreach (var category in _categories)
            {
                if (ImGui.Button(category, new Vector2(90, 24))) { _selectedCategory = category; PerformSearch(); }
                ImGui.SameLine();
            }
            ImGui.SameLine();
            if (ImGui.Button("Clear Filters", new Vector2(100, 24))) { _selectedCategory = "All"; searchText = string.Empty; results.Clear(); }

            ImGui.Separator();

            if (string.IsNullOrWhiteSpace(searchText))
            {
                ImGui.Text("Start typing to search your inventory, retainers, armory chest, glamour dresser...");
            }
            else
            {
                ImGui.TextColored(new Vector4(0.7f, 0.9f, 1f, 1f), $"Showing {results.Count} results");

                if (results.Count == 0)
                {
                    ImGui.Text($"No results found for \"{searchText}\"");
                }
                else
                {
                    // Sort results before drawing
                    var sortedResults = GetSortedResults();

                    if (ImGui.BeginTable("##results", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY))
                    {
                        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch);
                        ImGui.TableSetupColumn("Location", ImGuiTableColumnFlags.WidthFixed, 200);
                        ImGui.TableSetupColumn("Source", ImGuiTableColumnFlags.WidthFixed, 160);
                        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, 50);
                        ImGui.TableHeadersRow();

                        // Handle column clicks for sorting
                        if (ImGui.IsItemClicked()) { _sortColumn = 0; _sortAscending = !_sortAscending; }
                        ImGui.TableSetColumnIndex(1);
                        if (ImGui.IsItemClicked()) { _sortColumn = 1; _sortAscending = !_sortAscending; }
                        ImGui.TableSetColumnIndex(2);
                        if (ImGui.IsItemClicked()) { _sortColumn = 2; _sortAscending = !_sortAscending; }

                        // Draw sorted results
                        foreach (var result in sortedResults)
                        {
                            ImGui.TableNextRow();
                            ImGui.TableNextColumn();
                            ImGui.Text(result.ItemName);

                            ImGui.TableNextColumn();
                            ImGui.Text(result.Location);

                            ImGui.TableNextColumn();
                            ImGui.Text(result.Source);

                            ImGui.TableNextColumn();
                            if (ImGui.SmallButton("Copy")) ImGui.SetClipboardText(result.ItemName);
                        }

                        ImGui.EndTable();
                    }
                }
            }

            ImGui.End();
        }
        IsOpen = isOpen;

        if (!isOpen && IsOpen) SaveSettings();
    }

    private string searchText = string.Empty;
    private bool searchUnowned = false;
    private readonly List<SearchResult> results = new();

    private List<SearchResult> GetSortedResults()
    {
        var sorted = new List<SearchResult>(results);

        switch (_sortColumn)
        {
            case 0: // Item
                sorted = _sortAscending
                    ? sorted.OrderBy(r => r.ItemName).ToList()
                    : sorted.OrderByDescending(r => r.ItemName).ToList();
                break;
            case 1: // Location
                sorted = _sortAscending
                    ? sorted.OrderBy(r => r.Location).ToList()
                    : sorted.OrderByDescending(r => r.Location).ToList();
                break;
            case 2: // Source
                sorted = _sortAscending
                    ? sorted.OrderBy(r => r.Source).ToList()
                    : sorted.OrderByDescending(r => r.Source).ToList();
                break;
        }

        return sorted;
    }

    private void AddToHistory(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return;
        _searchHistory.Remove(term);
        _searchHistory.Insert(0, term);
        if (_searchHistory.Count > 5) _searchHistory.RemoveAt(5);
    }

    private void PerformSearch()
    {
        results.Clear();
        if (string.IsNullOrWhiteSpace(searchText) || Plugin.DataManager == null) return;

        var itemSheet = Plugin.DataManager.GetExcelSheet<Item>();
        if (itemSheet == null) return;

        var matchingItems = itemSheet
            .Where(item => FuzzyMatch(item.Name.ToString(), searchText))
            .Take(50);

        foreach (var item in matchingItems)
        {
            if (_selectedCategory != "All" && GetItemCategory(item) != _selectedCategory) continue;

            results.Add(new SearchResult
            {
                ItemName = item.Name.ToString(),
                Location = "Inventory / Armory / Retainer",
                Source = searchUnowned ? "Vendor / Dungeon / Craft" : "Owned"
            });
        }

        if (results.Count == 0)
        {
            results.Add(new SearchResult { ItemName = "No matching items found", Location = "Tip", Source = "Try a different search term" });
        }
    }

    private bool FuzzyMatch(string itemName, string searchTerm)
    {
        itemName = itemName.ToLower();
        searchTerm = searchTerm.ToLower();
        if (itemName.Contains(searchTerm)) return true;

        int searchIndex = 0;
        foreach (char c in itemName)
        {
            if (searchIndex < searchTerm.Length && c == searchTerm[searchIndex]) searchIndex++;
        }
        return searchIndex == searchTerm.Length;
    }

    private string GetItemCategory(Item item)
    {
        string name = item.Name.ToString().ToLower();
        if (name.Contains("sword") || name.Contains("axe") || name.Contains("bow") || name.Contains("staff") || name.Contains("dagger") || name.Contains("gun") || name.Contains("shield")) return "Weapons";
        if (name.Contains("armor") || name.Contains("helm") || name.Contains("gloves") || name.Contains("boots") || name.Contains("coat") || name.Contains("robe")) return "Armor";
        if (name.Contains("potion") || name.Contains("elixir") || name.Contains("food") || name.Contains("medicine")) return "Consumables";
        if (name.Contains("ore") || name.Contains("log") || name.Contains("leather") || name.Contains("cloth") || name.Contains("crystal") || name.Contains("shard")) return "Materials";
        return "Misc";
    }

    private void SaveSettings()
    {
        _config.LastSearch = searchText;
        _config.SearchUnowned = searchUnowned;
        _config.WindowPosition = Position;
        _config.WindowSize = Size;
    }

    private record SearchResult
    {
        public string ItemName { get; init; } = string.Empty;
        public string Location { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;
    }

    public void Dispose()
    {
        SaveSettings();
    }
}
