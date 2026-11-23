using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrMole.Presentation
{
    // One clock drives both the legacy rig and its station props. No gameplay time,
    // physics, particle spawning or Unity-global random state is involved.
    internal sealed class ResearcherPerformance
    {
        const float FadeSeconds = .4f;
        readonly Animation _animation;
        readonly ResearcherStationProps _station;
        readonly System.Random _random;
        readonly AnimationState _rest, _rare;
        readonly AnimationState[] _bag;
        AnimationState _current, _outgoing, _lastRoutine;
        string _currentName;
        int _next;
        float _elapsed, _switchAt, _speed;
        float _outgoingTime, _outgoingSpeed;

        internal bool HasRareClip => _rare != null;
        internal bool IsRare => _rare != null && _current == _rare;
        internal string CurrentClip => _currentName;
        internal float NormalizedPhase => _current == _rest ? 0f : Mathf.Repeat(_elapsed * _speed, _current.length) / _current.length;
        internal float TransitionWeight => _outgoing == null ? 1f : Mathf.SmoothStep(0f, 1f, _elapsed / FadeSeconds);

        internal ResearcherPerformance(LabEnvironment.Researcher researcher, System.Random random)
        {
            _animation = researcher.animation;
            _station = researcher.station;
            _random = random;
            _animation.playAutomatically = false;
            _animation.Stop();
            _animation.cullingType = AnimationCullingType.BasedOnRenderers;
            _rest = _animation["WorkingRest"];
            _rare = string.IsNullOrEmpty(researcher.rareClipName) ? null : _animation[researcher.rareClipName];
            var routines = new List<AnimationState>();
            foreach (AnimationState state in _animation)
            {
                state.enabled = false;
                state.speed = 0f;
                state.wrapMode = WrapMode.ClampForever;
                if (state != _rest && state != _rare) routines.Add(state);
            }
            if (_rest == null || _station == null || routines.Count != 4
                || (!string.IsNullOrEmpty(researcher.rareClipName) && _rare == null))
                throw new InvalidOperationException("Incomplete researcher animation or prop bindings on " + _animation.name);
            _bag = routines.ToArray();
            _next = _bag.Length;
        }

        internal void Reset()
        {
            if (_outgoing != null) _outgoing.enabled = false;
            if (_current != null) _current.enabled = false;
            _outgoing = null;
            _current = _rest;
            _currentName = "WorkingRest";
            _elapsed = 0f;
            _speed = 1f;
            _switchAt = .25f + (float)_random.NextDouble() * 1.75f;
            _current.enabled = true;
            Sample();
        }

        AnimationState NextRoutine()
        {
            if (_next == _bag.Length)
            {
                for (int i = _bag.Length - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);
                    (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
                }
                if (_bag[0] == _lastRoutine)
                {
                    int j = _random.Next(1, _bag.Length);
                    (_bag[0], _bag[j]) = (_bag[j], _bag[0]);
                }
                _next = 0;
            }
            _lastRoutine = _bag[_next++];
            return _lastRoutine;
        }

        // Returns true only at the boundary where the shared rare-event timer is consumed.
        internal bool Tick(float deltaTime, bool visible, bool requestRare)
        {
            if (!visible && !IsRare) return false;
            _elapsed += deltaTime;
            bool startedRare = false;
            bool changed = _elapsed >= _switchAt;
            if (changed)
            {
                float remainder = _elapsed - _switchAt;
                _outgoing = _current;
                _outgoingSpeed = _speed;
                _outgoingTime = _current == _rest ? 0f : _current.length - FadeSeconds * _speed;
                startedRare = requestRare && HasRareClip && visible;
                _current = startedRare ? _rare : NextRoutine();
                _currentName = _current.name;
                _elapsed = remainder;
                _speed = .94f + (float)_random.NextDouble() * .12f;
                int cycles = startedRare ? 1 : _random.Next(1, 4);
                _switchAt = (_current.length * cycles / _speed) - FadeSeconds;
                _current.enabled = true;
            }

            // An event may leave the field of view. Let it finish and clear its props;
            // ordinary offscreen activities can hold indefinitely without sampling a rig.
            if (visible || changed) Sample();
            return startedRare;
        }

        void Sample()
        {
            float weight = TransitionWeight;
            _current.weight = weight;
            float phase = NormalizedPhase;
            _current.time = phase * _current.length;
            if (_outgoing != null)
            {
                _outgoing.time = Mathf.Min(_outgoing.length, _outgoingTime + _elapsed * _outgoingSpeed);
                _outgoing.weight = 1f - weight;
                if (_elapsed >= FadeSeconds)
                {
                    _outgoing.enabled = false;
                    _outgoing = null;
                }
            }
            _animation.Sample();
            _station.Sample(_currentName, phase);
        }
    }
}
