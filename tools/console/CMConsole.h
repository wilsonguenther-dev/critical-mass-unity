// The console's window, for the Visual Studio project Unity writes (tools/console/patch_project.py puts it there).
// 1. Arguments: a UWP app gets no command line, so the player's arguments are read from the text file args.txt in the app's
//    own LocalState folder, one per line. No file (the normal case) = no arguments.
// 2. The B button: the system reads B as "back" and would leave the game; the game answers it itself.
// 3. The picture fills the whole TV at its real size, not the layout size the system gives ordinary apps.
#pragma once
#include <fstream>
#include <string>
#include <vector>

namespace CMConsole
{
    inline Platform::Array<Platform::String^>^ Arguments()
    {
        std::vector<Platform::String^> found;
        try
        {
            std::wstring path = Windows::Storage::ApplicationData::Current->LocalFolder->Path->Data();
            std::ifstream file((path + L"\\args.txt").c_str());
            std::string line;
            while (std::getline(file, line))
            {
                while (!line.empty() && (line.back() == '\r' || line.back() == ' ')) line.pop_back();
                if (!line.empty()) found.push_back(ref new Platform::String(std::wstring(line.begin(), line.end()).c_str()));
            }
        }
        catch (Platform::Exception^) { }
        auto result = ref new Platform::Array<Platform::String^>(static_cast<unsigned int>(found.size()));
        for (unsigned int i = 0; i < result->Length; i++) result[i] = found[i];
        return result;
    }

    inline void Window()
    {
        using namespace Windows::UI::ViewManagement;
        try
        {
            Windows::UI::Core::SystemNavigationManager::GetForCurrentView()->BackRequested +=
                ref new Windows::Foundation::EventHandler<Windows::UI::Core::BackRequestedEventArgs^>(
                    [](Platform::Object^, Windows::UI::Core::BackRequestedEventArgs^ e) { e->Handled = true; });
            ApplicationView::GetForCurrentView()->SetDesiredBoundsMode(ApplicationViewBoundsMode::UseCoreWindow);
            if (Windows::Foundation::Metadata::ApiInformation::IsTypePresent(L"Windows.UI.ViewManagement.ApplicationViewScaling"))
                ApplicationViewScaling::TrySetDisableLayoutScaling(true);
        }
        catch (Platform::Exception^) { }
    }
}
