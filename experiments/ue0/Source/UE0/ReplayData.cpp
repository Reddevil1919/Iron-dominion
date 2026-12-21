#include "ReplayData.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonSerializer.h"
#include "Misc/FileHelper.h"

bool ReadSequence(const FString& File, TArray<FReplaySlice>& Frames, FString& Error)
{
    FString Json;
    Error = TEXT("Replay missing or unreadable: ") + File;
    if (!FFileHelper::LoadFileToString(Json, *File)) return false;
    TSharedPtr<FJsonObject> Root;
    const TArray<TSharedPtr<FJsonValue>>* Rows = nullptr;
    Error = TEXT("Expected Desert Supply replay v1 at 20 Hz (201 samples)");
    if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Root) || !Root) return false;
    double Version, Hz, Player;
    FString Scenario, Units, Axes;
    if (!Root->TryGetNumberField(TEXT("version"), Version) || Version != 1 ||
        !Root->TryGetNumberField(TEXT("hz"), Hz) || Hz != 20 ||
        !Root->TryGetNumberField(TEXT("perspective"), Player) || Player != 1 ||
        !Root->TryGetStringField(TEXT("scenario"), Scenario) || Scenario != TEXT("desert_supply") ||
        !Root->TryGetStringField(TEXT("units"), Units) || Units != TEXT("m") ||
        !Root->TryGetStringField(TEXT("axes"), Axes) || Axes != TEXT("x-east,z-south,y-up") ||
        !Root->TryGetArrayField(TEXT("frames"), Rows) || Rows->Num() != 201) return false;

    TMap<int32, FString> Identities;
    for (const auto& Row : *Rows)
    {
        const TSharedPtr<FJsonObject>* Frame;
        const TArray<TSharedPtr<FJsonValue>> *List, *Events;
        double Tick;
        Error = FString::Printf(TEXT("Invalid frame or entity at tick %d"), Frames.Num());
        if (!Row->TryGetObject(Frame) || !(*Frame)->TryGetNumberField(TEXT("tick"), Tick) ||
            Tick != Frames.Num() || !(*Frame)->TryGetArrayField(TEXT("actors"), List) ||
            !(*Frame)->TryGetArrayField(TEXT("events"), Events) || Events->Num() > 1) return false;
        FString Event;
        if (Events->Num() && (!(*Events)[0]->TryGetString(Event) || Event != TEXT("move-accepted"))) return false;
        auto& Slice = Frames.AddDefaulted_GetRef();
        int32 Last = 0;
        for (const auto& Entry : *List)
        {
            const TSharedPtr<FJsonObject>* Object;
            if (!Entry->TryGetObject(Object)) return false;
            const auto& Fields = *Object;
            double Id, Team, X, Z, Y;
            bool Visible, Moving;
            FSample Sample;
            if (!Fields->TryGetNumberField(TEXT("id"), Id) || Id <= Last || Id > MAX_int32 || Id != int32(Id) ||
                !Fields->TryGetNumberField(TEXT("team"), Team) || Team != 1 ||
                !Fields->TryGetBoolField(TEXT("visible"), Visible) || !Visible ||
                !Fields->TryGetBoolField(TEXT("moving"), Moving) ||
                !Fields->TryGetStringField(TEXT("kind"), Sample.Kind) || Sample.Kind.IsEmpty() ||
                !Fields->TryGetNumberField(TEXT("x"), X) || FMath::Abs(X) > 128 ||
                !Fields->TryGetNumberField(TEXT("z"), Z) || FMath::Abs(Z) > 128 ||
                !Fields->TryGetNumberField(TEXT("y"), Y) || Y < 0 || Y > 20 ||
                !Fields->TryGetNumberField(TEXT("yaw"), Sample.Yaw) || FMath::Abs(Sample.Yaw) > 360 ||
                !Fields->TryGetNumberField(TEXT("width"), Sample.Width) || Sample.Width < 0 || Sample.Width > 32 ||
                !Fields->TryGetNumberField(TEXT("depth"), Sample.Depth) || Sample.Depth < 0 || Sample.Depth > 32)
                return false;
            for (TCHAR C : Sample.Kind) if (!FChar::IsAlpha(C)) return false;
            Last = int32(Id);
            if (Identities.Contains(Last) && Identities[Last] != Sample.Kind) return false;
            Identities.Add(Last, Sample.Kind);
            Sample.Position = ToWorld(X,Z,Y);
            Slice.Add(Last, Sample);
        }
    }
    for (int32 Tick : {0,100,200})
    {
        const auto& Slice = Frames[Tick];
        Error = FString::Printf(TEXT("Unexpected fixture at tick %d"), Tick);
        for (int32 Id : {1,2,7,18,19,20,21,22,23,24,25,26,27})
            if (!Slice.Contains(Id)) return false;
        if (Slice.Num() != 13 || Slice[24].Kind != TEXT("Tank") ||
            !Slice[24].Position.Equals(ToWorld(-80, Tick == 100 ? 37 : 52), 1)) return false;
    }
    Error.Reset();
    return true;
}
