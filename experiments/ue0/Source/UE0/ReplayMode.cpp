#include "ReplayMode.h"
#include "Camera/CameraActor.h"
#include "Camera/CameraComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/SkyLight.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "Components/LightComponent.h"
#include "Components/SkyLightComponent.h"
#include "GameFramework/PlayerController.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "ProceduralMeshComponent.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "UnrealClient.h"

IMPLEMENT_PRIMARY_GAME_MODULE(FDefaultGameModuleImpl, UE0, "UE0");

namespace
{
FString Local(const FString& Name)
{
    return FPaths::Combine(FPaths::ProjectDir(), TEXT("Local"), Name);
}

struct FSurface
{
    TArray<FVector> Points, Normals;
    TArray<int32> Indices;

    void Triangle(FVector A, FVector B, FVector C)
    {
        const FVector N = FVector::CrossProduct(B-A, C-A).GetSafeNormal();
        const int32 Base = Points.Num();
        Points.Append({A,B,C});
        Normals.Append({N,N,N});
        Indices.Append({Base,Base+2,Base+1});
    }
};
}

AReplayMode::AReplayMode()
{
    DefaultPawnClass = nullptr;
    PrimaryActorTick.bCanEverTick = true;
    PrimaryActorTick.bStartWithTickEnabled = true;
}

void AReplayMode::Fail(const FString& Message)
{
    UE_LOG(LogTemp, Error, TEXT("UE0: %s"), *Message);
    GEngine->AddOnScreenDebugMessage(-1, 120.f, FColor::Red, Message);
    SetActorTickEnabled(false);
    if (Capture || Load >= 0 || FParse::Param(FCommandLine::Get(), TEXT("VerifyReplay")))
        FPlatformMisc::RequestExitWithStatus(false, 2);
}

UProceduralMeshComponent* AReplayMode::MakeModel(const FString& Kind)
{
    TArray<FString> Lines;
    if (!FFileHelper::LoadFileToStringArray(Lines, *Local(Kind + TEXT(".mesh"))) || Lines.IsEmpty())
        return nullptr;
    TMap<int32, FSurface> Surfaces;
    for (const FString& Line : Lines)
    {
        TArray<FString> Fields;
        Line.ParseIntoArrayWS(Fields);
        if (Fields.Num() != 10) return nullptr;
        const int32 Paint = FCString::Atoi(*Fields[0]);
        auto Point = [&](int32 I) {
            return ToWorld(FCString::Atod(*Fields[I]), FCString::Atod(*Fields[I+2]), FCString::Atod(*Fields[I+1]));
        };
        // Godot XYZ to UE north/east/up reverses handedness.
        Surfaces.FindOrAdd(Paint).Triangle(Point(1), Point(7), Point(4));
    }
    auto* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
    if (!Base) return nullptr;
    auto* Actor = GetWorld()->SpawnActor<AActor>();
    auto* Mesh = NewObject<UProceduralMeshComponent>(Actor);
    Actor->SetRootComponent(Mesh);
    Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    Mesh->RegisterComponent();
    const FColor Colors[] = {
        FColor(163,153,132), FColor(84,92,88), FColor(47,52,54), FColor(39,75,92),
        FColor(188,161,117), Enhanced ? FColor(45,164,205) : FColor(81,139,164),
        FColor(220,153,58), FColor(100,115,96), FColor(204,159,108), FColor(192,141,90),
        FColor(171,127,87), FColor(119,101,80), FColor(79,73,68), FColor(143,123,96)
    };
    for (auto& Pair : Surfaces)
    {
        if (Pair.Key < 0 || Pair.Key >= int32(UE_ARRAY_COUNT(Colors))) return nullptr;
        auto& S = Pair.Value;
        Mesh->CreateMeshSection(Pair.Key,S.Points,S.Indices,S.Normals,{},TArray<FColor>(),{},false);
        auto* Material = UMaterialInstanceDynamic::Create(Base, Mesh);
        Material->SetVectorParameterValue(TEXT("Color"), FLinearColor::FromSRGBColor(Colors[Pair.Key]));
        Mesh->SetMaterial(Pair.Key, Material);
    }
    return Mesh;
}

void AReplayMode::BeginPlay()
{
    Super::BeginPlay();
    const TCHAR* Args = FCommandLine::Get();
    Enhanced = FParse::Param(Args,TEXT("Enhanced"));
    FParse::Value(Args,TEXT("CaptureView="),Capture);
    FParse::Value(Args,TEXT("Actors="),Load);
    FString Path, Error;
    if (!FParse::Value(Args,TEXT("ReplayFile="),Path)) Path = Local(TEXT("replay.json"));
    if (!ReadSequence(Path, Frames, Error)) return Fail(Error);
    Player = GetWorld()->GetFirstPlayerController();
    if (!Player) return Fail(TEXT("Missing local player"));
    Camera = GetWorld()->SpawnActor<ACameraActor>();
    Player->bAutoManageActiveCameraTarget = false;
    Player->SetViewTarget(Camera);
    Player->bShowMouseCursor = !Capture && Load < 0;
    SetView(Capture ? Capture : 1);
    auto* Sun = GetWorld()->SpawnActor<ADirectionalLight>();
    Sun->GetLightComponent()->SetMobility(EComponentMobility::Movable);
    Sun->SetActorRotation(FRotator(-35,-65,0));
    Sun->GetLightComponent()->SetIntensity(Enhanced ? 5.f : 4.f);
    Sun->GetLightComponent()->SetLightColor(FLinearColor(1.f,.82f,.64f));
    auto* Sky = GetWorld()->SpawnActor<ASkyLight>();
    Sky->GetLightComponent()->SetMobility(EComponentMobility::Movable);
    Sky->GetLightComponent()->RecaptureSky();
    if (!MakeModel(Enhanced ? TEXT("B") : TEXT("A"))) return Fail(TEXT("Missing terrain. Run prepare.py"));
    for (const auto& Slice : Frames)
        for (const auto& Pair : Slice)
        {
            if (Models.Contains(Pair.Key)) continue;
            auto* Mesh = MakeModel(Pair.Value.Kind);
            if (!Mesh) return Fail(TEXT("Missing mesh or material: ") + Pair.Value.Kind);
            if (Pair.Value.Width > 0)
                Mesh->SetWorldScale3D(FVector(Pair.Value.Depth/10,Pair.Value.Width/10,1));
            Models.Add(Pair.Key, Mesh);
        }
    if (Load != -1 && Load != 0 && Load != 200 && Load != 400) return Fail(TEXT("Invalid workload"));
    for (int32 I=0; I<Load; ++I)
    {
        auto* Mesh = MakeModel(TEXT("InfantrySquad"));
        if (!Mesh) return Fail(TEXT("Missing crowd mesh"));
        Crowd.Add(Mesh);
    }
    Playing = !Capture;
    Present();
    UE_LOG(LogTemp, Display, TEXT("UE0_READY frames=%d actors=%d"), Frames.Num(), Models.Num());
    if (FParse::Param(Args,TEXT("VerifyReplay")))
    {
        for (int32 T : {0,100,200})
        {
            Cursor = T;
            Present();
            for (const auto& Pair : Frames[T])
                if (!Models[Pair.Key]->GetComponentLocation().Equals(Pair.Value.Position,1))
                    return Fail(TEXT("Replay transform mismatch"));
        }
        UE_LOG(LogTemp, Display, TEXT("UE0_VERIFIED"));
        FPlatformMisc::RequestExit(false);
    }
}

void AReplayMode::SetView(int32 Index)
{
    const FVector Focus[] = {ToWorld(-76,52),ToWorld(-80,47,1),ToWorld(-124,-74)};
    const FVector Offset[] = {ToWorld(26,25,36),ToWorld(43,43,59),ToWorld(296,296,212)};
    const float Heights[] = {53,60,156};
    const int32 I = FMath::Clamp(Index-1,0,2);
    Camera->SetActorLocationAndRotation(Focus[I]+Offset[I],(-Offset[I]).Rotation());
    auto* Lens = Camera->GetCameraComponent();
    Lens->SetProjectionMode(ECameraProjectionMode::Orthographic);
    Lens->SetOrthoWidth(Heights[I]*100.f*16/9);
    Lens->bConstrainAspectRatio = false;
}

void AReplayMode::Present()
{
    const int32 T = FMath::FloorToInt(Cursor);
    const auto& Next = Frames[FMath::Min(T+1,200)];
    for (const auto& Pair : Models)
    {
        auto* Mesh = Pair.Value;
        const auto* A = Frames[T].Find(Pair.Key);
        Mesh->SetVisibility(A != nullptr);
        if (!A) continue;
        const auto* B = Next.Find(Pair.Key);
        const FVector Pos = B ? FMath::Lerp(A->Position,B->Position,Cursor-T) : A->Position;
        Mesh->SetWorldLocationAndRotation(Pos, FRotator(0,A->Yaw,0));
    }
    if (!Frames[T].Contains(Selected)) Selected = 0;
}

void AReplayMode::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    if (!Camera || !Player || Frames.Num() != 201) return;
    if (Capture)
    {
        if (++Age == 120)
        {
            const FString Name = FString::Printf(TEXT("%s%d.png"),Enhanced ? TEXT("B") : TEXT("A"),Capture);
            FScreenshotRequest::RequestScreenshot(FPaths::ConvertRelativePathToFull(Local(Name)), false, false);
        }
        if (Age > 125 && !FScreenshotRequest::IsScreenshotRequested()) FPlatformMisc::RequestExit(false);
        return;
    }
    if (Load >= 0) return Measure();
    auto Press = [&](FKey Key) { return Player->WasInputKeyJustPressed(Key); };
    if (Press(EKeys::One) || Press(EKeys::Home)) SetView(1);
    if (Press(EKeys::Two)) SetView(2);
    if (Press(EKeys::Three)) SetView(3);
    auto* Lens = Camera->GetCameraComponent();
    const int32 Wheel = int(Press(EKeys::MouseScrollDown))-int(Press(EKeys::MouseScrollUp));
    Lens->SetOrthoWidth(FMath::Clamp(Lens->OrthoWidth + Wheel*600.f, 1200.f, 32000.f));
    const double Forward = int(Player->IsInputKeyDown(EKeys::W))-int(Player->IsInputKeyDown(EKeys::S));
    const double Right = int(Player->IsInputKeyDown(EKeys::D))-int(Player->IsInputKeyDown(EKeys::A));
    Camera->AddActorWorldOffset((Camera->GetActorForwardVector().GetSafeNormal2D()*Forward +
        Camera->GetActorRightVector()*Right)*DeltaSeconds*Lens->OrthoWidth*.5);
    if (Press(EKeys::SpaceBar)) Playing = !Playing;
    if (Press(EKeys::R)) Cursor = 0;
    if (Press(EKeys::Period))
    {
        Playing = false;
        Cursor = FMath::Min(200., FMath::FloorToDouble(Cursor)+1.);
    }
    if (Playing) Cursor = FMath::Fmod(Cursor+20.*DeltaSeconds,201.);
    Present();
    if (Press(EKeys::LeftMouseButton))
    {
        float MouseX, MouseY;
        FVector2D Screen;
        Selected = 0;
        double Best = 35;
        if (Player->GetMousePosition(MouseX,MouseY))
            for (const auto& Pair : Frames[FMath::FloorToInt(Cursor)])
            {
                if (Pair.Value.Width > 0 || !Player->ProjectWorldLocationToScreen(
                    Models[Pair.Key]->GetComponentLocation(),Screen)) continue;
                const double Distance = FVector2D::Distance(FVector2D(MouseX,MouseY),Screen);
                if (Distance < Best) { Selected = Pair.Key; Best = Distance; }
            }
    }
    GEngine->AddOnScreenDebugMessage(73,1,FColor::White,FString::Printf(
        TEXT("UE0 | %s | tick %d | selected ID %d"),Playing ? TEXT("Play") : TEXT("Pause"),
        FMath::FloorToInt(Cursor),Selected));
}

void AReplayMode::Measure()
{
    const double Now = FPlatformTime::Seconds();
    if (!Start)
    {
        Start = Last = Now;
        Samples = TEXT("elapsed,frame_ms,projected,working_bytes\n");
    }
    const double Time = Now-Start;
    const double Phase = 2*PI*Time/10;
    Cursor = FMath::Fmod(Time*20,200.);
    Present();
    Camera->GetCameraComponent()->SetOrthoWidth((Load ? 19500.f : 9600.f) + 800.f*FMath::Sin(Phase));
    const FVector Center = ToWorld(-76,52);
    const FVector Side = Camera->GetActorRightVector();
    const FVector Ahead = Camera->GetActorForwardVector().GetSafeNormal2D();
    const int32 Rows = Load / 20;
    for (int32 I=0; I<Crowd.Num(); ++I)
    {
        const double X = (I%20 - 9.5)*640 + 230*FMath::Cos(Phase+I);
        const double Y = (I/20 - (Rows-1)*.5)*540 + 160*FMath::Sin(Phase+I);
        Crowd[I]->SetWorldLocation(Center + X*Side + Y*Ahead);
    }
    if (Time >= 30)
    {
        int32 Width, Height, Count = 0;
        Player->GetViewportSize(Width, Height);
        auto CountProjected = [&](UProceduralMeshComponent* Mesh) {
            FVector2D Pixel;
            if (Mesh->IsVisible() && Player->ProjectWorldLocationToScreen(Mesh->GetComponentLocation(),Pixel)
                && Pixel.X >= 0 && Pixel.X < Width && Pixel.Y >= 0 && Pixel.Y < Height) ++Count;
        };
        for (auto* Mesh : Crowd) CountProjected(Mesh);
        if (!Load) for (const auto& Pair : Models) CountProjected(Pair.Value);
        Samples += FString::Printf(TEXT("%.6f,%.6f,%d,%llu\n"), Time-30, (Now-Last)*1000,
            Count, static_cast<unsigned long long>(FPlatformMemory::GetStats().UsedPhysical));
    }
    Last = Now;
    if (Time >= 90)
    {
        if (!FFileHelper::SaveStringToFile(Samples,*Local(TEXT("frames.csv")),FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM))
            return Fail(TEXT("Could not write frames.csv"));
        SetActorTickEnabled(false);
        FPlatformMisc::RequestExit(false);
    }
}
