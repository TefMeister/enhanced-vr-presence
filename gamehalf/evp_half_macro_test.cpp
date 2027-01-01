// evp_half_macro_test.cpp -- does the half build inside a Windows plugin? Windows' own headers make the words near, far
// and small into macros (minwindef.h, rpcndr.h; Silent Hill 2's plugin met them on 2027-01-01). Compile-only: the standard
// headers first, as a plugin has them, then the macros, then the half. run_test.bat builds it; it has nothing to run.
#include <algorithm>
#include <chrono>
#include <cmath>
#include <condition_variable>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <map>
#include <memory>
#include <mutex>
#include <sstream>
#include <string>
#include <system_error>
#include <thread>
#include <vector>

#define near
#define far
#define small char

#include "evp_half.h"

int main() { return 0; }
