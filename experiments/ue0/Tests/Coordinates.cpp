#include "../Source/UE0/Space.h"
#include <cassert>
#include <cmath>

struct Point { double X, Y, Z; };

int main()
{
    const auto Origin = ReplayCoordinates<Point>(0,0,0);
    assert(Origin.X == 0 && Origin.Y == 0 && Origin.Z == 0);
    assert(ReplayCoordinates<Point>(1,0,0).Y == 100);
    assert(ReplayCoordinates<Point>(0,-1,0).X == 100);
    for (int I = -12800; I <= 12800; ++I)
    {
        const double East = I / 100.;
        const auto V = ReplayCoordinates<Point>(East, -East, 12);
        assert(std::abs(V.Y / 100 - East) <= .01);
        assert(std::abs(-V.X / 100 + East) <= .01);
        assert(V.Z == 1200);
    }
}
