#pragma once
#include "CoreMinimal.h"
#include "Space.h"

struct FSample
{
    FString Kind;
    FVector Position;
    double Yaw;
    double Width;
    double Depth;
};

using FReplaySlice = TMap<int32, FSample>;

inline FVector ToWorld(double X, double Z, double Y = 0)
{
    return ReplayCoordinates<FVector>(X, Z, Y);
}

bool ReadSequence(const FString& File, TArray<FReplaySlice>& Frames, FString& Error);
