#pragma once

// Map east, south and altitude in metres to north, east and altitude in cm.
template<class Vector>
Vector ReplayCoordinates(double East, double South, double Height)
{
    return Vector(-100 * South, 100 * East, 100 * Height);
}
