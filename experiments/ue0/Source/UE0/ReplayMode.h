#pragma once
#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "ReplayData.h"
#include "ReplayMode.generated.h"

class ACameraActor;
class UProceduralMeshComponent;

UCLASS()
class AReplayMode : public AGameModeBase
{
    GENERATED_BODY()
public:
    AReplayMode();
    virtual void BeginPlay() override;
    virtual void Tick(float DeltaSeconds) override;
private:
    void SetView(int32 Index);
    void Present();
    void Fail(const FString& Message);
    void Measure();
    UProceduralMeshComponent* MakeModel(const FString& Kind);

    TArray<FReplaySlice> Frames;
    TMap<int32, UProceduralMeshComponent*> Models;
    TArray<UProceduralMeshComponent*> Crowd;
    ACameraActor* Camera = nullptr;
    APlayerController* Player = nullptr;
    int32 Selected = 0;
    double Cursor = 0;
    bool Playing = true;
    bool Enhanced = false;
    int32 Capture = 0;
    int32 Age = 0;
    int32 Load = -1;
    double Start = 0;
    double Last = 0;
    FString Samples;
};
